using FluentValidation;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Features.ProjectManagement.JoinAllAccessProject;

public sealed record JoinAllAccessProjectCommand : ICommand
{
    public required Guid WorkspaceId { get; init; }
    public required Guid ProjectId { get; init; }
}

public sealed class JoinAllAccessProjectCommandValidator : AbstractValidator<JoinAllAccessProjectCommand>
{
    public JoinAllAccessProjectCommandValidator()
    {
        RuleFor(x => x.WorkspaceId)
            .NotEmpty();

        RuleFor(x => x.ProjectId)
            .NotEmpty();
    }
}

public sealed class JoinAllAccessProjectCommandHandler(ApplicationDbContext dbContext, AccessGuard access, TimeProvider timeProvider) : ICommandHandler<JoinAllAccessProjectCommand>
{
    public async Task ExecuteAsync(JoinAllAccessProjectCommand command, CancellationToken ct = default)
    {
        // Keeps the member from being removed from the workspace until this is committed.
        await dbContext.LockWorkspaceMembersAsync(command.WorkspaceId, ct);

        // A project that the caller can see without being a member is an all-access project of their workspace.
        var (project, role, user) = await access.RequireVisibleProjectAsync(command.WorkspaceId, command.ProjectId, ct);

        if (role is not null)
        {
            throw new DomainException(ProjectErrors.AlreadyMember);
        }

        dbContext.ProjectUsers.Add(new ProjectUser
        {
            ProjectId = project.Id,
            UserId = user.Id,
            RoleName = Role.Viewer,
            JoinedUtc = timeProvider.GetUtcNow().UtcDateTime
        });

        await dbContext.SaveChangesAsync(ct);
    }
}
