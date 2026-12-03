using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;

namespace Skycamp.ApiService.Features.ProjectManagement.UpdateWorkspace;

public sealed record UpdateWorkspaceCommand : ICommand
{
    public required Guid Id { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public required string EditUserName { get; set; }
}

public sealed class UpdateWorkspaceCommandValidator : AbstractValidator<UpdateWorkspaceCommand>
{
    public UpdateWorkspaceCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty();

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.Description)
            .MaximumLength(500)
            .When(x => !string.IsNullOrEmpty(x.Description));

        RuleFor(x => x.EditUserName)
            .NotEmpty();
    }
}

public sealed class UpdateWorkspaceCommandHandler(ApplicationDbContext dbContext, UserManager<ApplicationUser> userManager, TimeProvider timeProvider) : FastEndpoints.CommandHandler<UpdateWorkspaceCommand>, ICommandHandler<UpdateWorkspaceCommand>
{
    public override async Task ExecuteAsync(UpdateWorkspaceCommand command, CancellationToken ct)
    {
        var editUser = await userManager.FindByNameAsync(command.EditUserName);

        if (editUser == null)
        {
            ThrowError("User does not exist", statusCode: 500);
        }

        var workspace = await dbContext.Workspaces.FirstOrDefaultAsync(w => w.Id == command.Id, ct);

        if (workspace == null)
        {
            ThrowError("Workspace does not exist", statusCode: 404);
        }

        var workspaceUser = await dbContext.WorkspaceUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(wu => wu.WorkspaceId == command.Id && wu.UserId == editUser.Id, ct);

        if (workspaceUser is not { RoleName: "Owner" or "Admin" })
        {
            ThrowError("You do not have access to edit this workspace", statusCode: 403);
        }

        workspace.Name = command.Name.Trim();
        workspace.Description = command.Description?.Trim();
        workspace.LastUpdatedUtc = timeProvider.GetUtcNow().UtcDateTime;

        await dbContext.SaveChangesAsync(ct);
    }
}
