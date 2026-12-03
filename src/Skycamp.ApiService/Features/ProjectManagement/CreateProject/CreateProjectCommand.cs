using FluentValidation;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Messaging;
using Skycamp.ApiService.Data.ProjectManagement;
using Skycamp.Contracts.Events;

namespace Skycamp.ApiService.Features.ProjectManagement.CreateProject;

public sealed record CreateProjectCommand : ICommand<CreateProjectResult>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; }
    public required Guid WorkspaceId { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public required bool IsAllAccess { get; set; }
}

public sealed class CreateProjectCommandValidator : AbstractValidator<CreateProjectCommand>
{
    public CreateProjectCommandValidator()
    {
        RuleFor(x => x.WorkspaceId)
            .NotEmpty();

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.Description)
            .MaximumLength(500)
            .When(x => !string.IsNullOrEmpty(x.Description));

        RuleFor(x => x.IsAllAccess)
            .NotNull();
    }
}

public sealed record CreateProjectResult
{
    public required Guid Id { get; set; }
}

public sealed class CreateProjectCommandHandler(ApplicationDbContext dbContext, AccessGuard access, TimeProvider timeProvider) : ICommandHandler<CreateProjectCommand, CreateProjectResult>
{
    public async Task<CreateProjectResult> ExecuteAsync(CreateProjectCommand command, CancellationToken ct = default)
    {
        // Keeps the member from being removed from the workspace until this is committed.
        await dbContext.LockWorkspaceMembersAsync(command.WorkspaceId, ct);

        var (workspace, _, user) = await access.RequireWorkspaceAsync(command.WorkspaceId, Permission.CreateProjects, ct);
        var now = timeProvider.GetUtcNow().UtcDateTime;

        var project = new Project
        {
            WorkspaceId = workspace.Id,
            Name = command.Name.Trim(),
            Description = command.Description?.Trim(),
            CreateUserId = user.Id,
            CreatedUtc = now,
            LastUpdatedUtc = now,
            IsAllAccess = command.IsAllAccess
        };

        dbContext.Projects.Add(project);
        dbContext.BoardColumns.AddRange(BoardColumn.CreateDefaults(project));
        dbContext.ProjectUsers.Add(new ProjectUser
        {
            ProjectId = project.Id,
            UserId = user.Id,
            RoleName = Role.Owner,
            JoinedUtc = now
        });
        dbContext.OutboxMessages.Add(OutboxMessage.Create(new ProjectCreatedEventV1
        {
            EventId = Guid.CreateVersion7(),
            OccurredUtc = now,
            WorkspaceId = project.WorkspaceId,
            ProjectId = project.Id,
            ProjectName = project.Name,
            ActorUserId = user.Id,
            ActorDisplayName = user.DisplayName,
            Description = project.Description,
            IsAllAccess = project.IsAllAccess
        }));

        await dbContext.SaveChangesAsync(ct);

        return new CreateProjectResult
        {
            Id = project.Id
        };
    }
}
