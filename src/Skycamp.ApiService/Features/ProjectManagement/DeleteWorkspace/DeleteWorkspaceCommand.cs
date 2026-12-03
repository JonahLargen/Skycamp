using FluentValidation;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Http;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;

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

public sealed class DeleteWorkspaceCommandHandler(ApplicationDbContext dbContext, AccessGuard access) : ICommandHandler<DeleteWorkspaceCommand>
{
    public async Task ExecuteAsync(DeleteWorkspaceCommand command, CancellationToken ct = default)
    {
        var (workspace, _, _) = await access.RequireWorkspaceAsync(command.Id, Permission.DeleteWorkspace, ct);

        command.ExpectedVersion.Require(workspace.RowVersion);

        var projects = dbContext.Projects.Where(p => p.WorkspaceId == workspace.Id);
        var projectIds = projects.Select(p => p.Id);

        dbContext.Todos.RemoveRange(dbContext.Todos.Where(t => projectIds.Contains(t.ProjectId)));
        dbContext.BoardColumns.RemoveRange(dbContext.BoardColumns.Where(c => projectIds.Contains(c.ProjectId)));
        dbContext.ProjectActivities.RemoveRange(dbContext.ProjectActivities.Where(pa => projectIds.Contains(pa.ProjectId)));
        dbContext.ProjectUsers.RemoveRange(dbContext.ProjectUsers.Where(pu => projectIds.Contains(pu.ProjectId)));
        dbContext.Projects.RemoveRange(projects);
        dbContext.WorkspaceUsers.RemoveRange(dbContext.WorkspaceUsers.Where(wu => wu.WorkspaceId == workspace.Id));
        dbContext.Workspaces.Remove(workspace);

        await dbContext.SaveChangesAsync(ct);
    }
}
