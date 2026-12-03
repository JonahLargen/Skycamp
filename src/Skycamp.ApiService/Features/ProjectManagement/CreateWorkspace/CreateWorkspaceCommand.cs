using FluentValidation;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Features.ProjectManagement.CreateWorkspace;

public sealed record CreateWorkspaceCommand : ICommand<CreateWorkspaceResult>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; }
    public required string Name { get; set; }
    public string? Description { get; set; }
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

public sealed class CreateWorkspaceCommandHandler(ApplicationDbContext dbContext, ICurrentUser currentUser, TimeProvider timeProvider) : ICommandHandler<CreateWorkspaceCommand, CreateWorkspaceResult>
{
    public async Task<CreateWorkspaceResult> ExecuteAsync(CreateWorkspaceCommand command, CancellationToken ct = default)
    {
        var user = await currentUser.GetAsync(ct);
        var now = timeProvider.GetUtcNow().UtcDateTime;

        var workspace = new Workspace
        {
            Name = command.Name.Trim(),
            Description = command.Description?.Trim(),
            CreateUserId = user.Id,
            CreatedUtc = now,
            LastUpdatedUtc = now
        };

        dbContext.Workspaces.Add(workspace);
        dbContext.WorkspaceUsers.Add(new WorkspaceUser
        {
            WorkspaceId = workspace.Id,
            UserId = user.Id,
            RoleName = Role.Owner,
            JoinedUtc = now
        });

        await dbContext.SaveChangesAsync(ct);

        return new CreateWorkspaceResult
        {
            Id = workspace.Id
        };
    }
}
