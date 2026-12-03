using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Http;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Features.ProjectManagement.DeleteWorkspace;

public sealed record DeleteWorkspaceCommand : ICommand
{
    public required VersionPrecondition ExpectedVersion { get; init; }
    public required Guid Id { get; set; }
}

public sealed class DeleteWorkspaceCommandValidator : AbstractValidator<DeleteWorkspaceCommand>
{
    public DeleteWorkspaceCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty();
    }
}

public sealed class DeleteWorkspaceCommandHandler(ApplicationDbContext dbContext, AccessGuard access, TimeProvider timeProvider) : ICommandHandler<DeleteWorkspaceCommand>
{
    public async Task ExecuteAsync(DeleteWorkspaceCommand command, CancellationToken ct = default)
    {
        var (workspace, _, user) = await access.RequireWorkspaceAsync(command.Id, Permission.DeleteWorkspace, ct);

        command.ExpectedVersion.Require(workspace.RowVersion);

        var projects = await dbContext.Projects
            .Where(p => p.WorkspaceId == workspace.Id)
            .Select(p => new { Project = p, IsVisible = p.IsAllAccess || p.Users.Any(pu => pu.UserId == user.Id) })
            .ToListAsync(ct);

        // Nobody deletes what they cannot see. The answer reveals no more than that there is something.
        if (projects.Any(p => !p.IsVisible))
        {
            throw new DomainException(WorkspaceErrors.HiddenProjects);
        }

        // Locks the workspace before its projects, like the membership changes do.
        dbContext.Entry(workspace).Property(w => w.LastUpdatedUtc).IsModified = true;

        await dbContext.DeleteProjectsAsync([.. projects.Select(p => p.Project)], user.Id, user.DisplayName, timeProvider.GetUtcNow().UtcDateTime, ct);
        await dbContext.WorkspaceUsers.Where(wu => wu.WorkspaceId == workspace.Id).ExecuteDeleteAsync(ct);

        dbContext.Workspaces.Remove(workspace);

        await dbContext.SaveChangesAsync(ct);
    }
}
