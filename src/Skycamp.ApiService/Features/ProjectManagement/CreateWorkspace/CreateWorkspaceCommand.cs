using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Features.ProjectManagement.CreateWorkspace;

public sealed record CreateWorkspaceCommand : ICommand<CreateWorkspaceResult>
{
    public required string Name { get; set; }
    public string? Description { get; set; }
    public required string CreateUserName { get; set; }
}

public sealed class CreateWorkspaceCommandValidator : AbstractValidator<CreateWorkspaceCommand>
{
    public CreateWorkspaceCommandValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.Description)
            .MaximumLength(500)
            .When(x => !string.IsNullOrEmpty(x.Description));
    }
}

public sealed record CreateWorkspaceResult
{
    public required Guid Id { get; set; }
}

public sealed class CreateWorkspaceCommandHandler(ApplicationDbContext dbContext, UserManager<ApplicationUser> userManager, TimeProvider timeProvider) : FastEndpoints.CommandHandler<CreateWorkspaceCommand, CreateWorkspaceResult>, ICommandHandler<CreateWorkspaceCommand, CreateWorkspaceResult>
{
    public override async Task<CreateWorkspaceResult> ExecuteAsync(CreateWorkspaceCommand command, CancellationToken ct)
    {
        var createUser = await userManager.FindByNameAsync(command.CreateUserName);

        if (createUser == null)
        {
            ThrowError("User does not exist", statusCode: 500);
        }

        var result = await dbContext.Workspaces.AddAsync(new Workspace
        {
            Name = command.Name.Trim(),
            Description = command.Description?.Trim(),
            CreateUserId = createUser.Id,
            CreatedUtc = timeProvider.GetUtcNow().UtcDateTime,
            LastUpdatedUtc = timeProvider.GetUtcNow().UtcDateTime
        }, ct);

        await dbContext.WorkspaceUsers.AddAsync(new WorkspaceUser
        {
            WorkspaceId = result.Entity.Id,
            UserId = createUser.Id,
            RoleName = "Owner",
            JoinedUtc = timeProvider.GetUtcNow().UtcDateTime
        }, ct);

        await dbContext.SaveChangesAsync(ct);

        return new CreateWorkspaceResult
        {
            Id = result.Entity.Id
        };
    }
}
