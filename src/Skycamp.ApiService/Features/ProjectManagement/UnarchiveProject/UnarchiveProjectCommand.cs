using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;

namespace Skycamp.ApiService.Features.ProjectManagement.UnarchiveProject;

public sealed record UnarchiveProjectCommand : ICommand<UnarchiveProjectResult>
{
    public required Guid ProjectId { get; set; }
    public required Guid WorkspaceId { get; set; }
    public required string UnarchiveUserName { get; set; }
}

public sealed class UnarchiveProjectCommandValidator : AbstractValidator<UnarchiveProjectCommand>
{
    public UnarchiveProjectCommandValidator()
    {
        RuleFor(x => x.ProjectId)
            .NotEmpty();

        RuleFor(x => x.WorkspaceId)
            .NotEmpty();

        RuleFor(x => x.UnarchiveUserName)
            .NotEmpty();
    }
}

public sealed class UnarchiveProjectResult
{
    public required bool IsArchived { get; set; }
}

public sealed class UnarchiveProjectCommandHandler(ApplicationDbContext dbContext, UserManager<ApplicationUser> userManager, TimeProvider timeProvider) : FastEndpoints.CommandHandler<UnarchiveProjectCommand, UnarchiveProjectResult>, ICommandHandler<UnarchiveProjectCommand, UnarchiveProjectResult>
{
    public override async Task<UnarchiveProjectResult> ExecuteAsync(UnarchiveProjectCommand command, CancellationToken ct = default)
    {
        var user = await userManager.FindByNameAsync(command.UnarchiveUserName);

        if (user == null)
        {
            ThrowError("User does not exist", statusCode: 500);
        }

        var project = await dbContext.Projects
            .FirstOrDefaultAsync(p => p.Id == command.ProjectId && p.WorkspaceId == command.WorkspaceId, ct);

        if (project == null)
        {
            ThrowError("Project does not exist", statusCode: 404);
        }

        var projectUser = await dbContext.ProjectUsers
            .FirstOrDefaultAsync(pu => pu.ProjectId == project.Id && pu.UserId == user.Id, ct);

        if (projectUser is not { RoleName: "Owner" or "Admin" })
        {
            ThrowError("You do not have access to unarchive this project", statusCode: 403);
        }

        if (project.ArchivedUtc == null)
        {
            ThrowError("Project is not archived", statusCode: 400);
        }

        project.ArchivedUtc = null;
        project.LastUpdatedUtc = timeProvider.GetUtcNow().UtcDateTime;

        dbContext.Projects.Update(project);

        try
        {
            await dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            ThrowError("Project was updated by another process. Please retry.", statusCode: 409);
        }

        return new UnarchiveProjectResult
        {
            IsArchived = false
        };
    }
}
