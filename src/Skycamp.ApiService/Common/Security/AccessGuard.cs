using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Common.Security;

public sealed record WorkspaceAccess(Workspace Workspace, Role Role, AppUser User);

public sealed record ProjectAccess(Project Project, Role Role, AppUser User);

// Callers who cannot see a resource get the same answer as for one that does not exist.
public sealed class AccessGuard(ApplicationDbContext dbContext, ICurrentUser currentUser)
{
    public async Task<WorkspaceAccess> RequireWorkspaceAsync(Guid workspaceId, Permission permission, CancellationToken ct)
    {
        var user = await currentUser.GetAsync(ct);

        var membership = await dbContext.WorkspaceUsers
            .Where(wu => wu.WorkspaceId == workspaceId && wu.UserId == user.Id)
            .Select(wu => new { wu.Workspace, wu.RoleName })
            .FirstOrDefaultAsync(ct)
            ?? throw new DomainException(WorkspaceErrors.NotFound);

        if (!PermissionPolicy.Allows(membership.RoleName, permission))
        {
            throw new DomainException(WorkspaceErrors.Forbidden);
        }

        return new WorkspaceAccess(membership.Workspace, membership.RoleName, user);
    }

    public Task<ProjectAccess> RequireProjectAsync(Guid workspaceId, Guid projectId, Permission permission, CancellationToken ct) =>
        RequireProjectAsync(dbContext.Projects.Where(p => p.Id == projectId && p.WorkspaceId == workspaceId), permission, ProjectErrors.NotFound, ct);

    public Task<ProjectAccess> RequireProjectAsync(Guid projectId, Permission permission, CancellationToken ct) =>
        RequireProjectAsync(dbContext.Projects.Where(p => p.Id == projectId), permission, ProjectErrors.NotFound, ct);

    public Task<ProjectAccess> RequireProjectOfTodoAsync(Guid todoId, Permission permission, CancellationToken ct) =>
        RequireProjectAsync(
            dbContext.Projects.Where(p => dbContext.Todos.Any(t => t.Id == todoId && t.ProjectId == p.Id)), permission, TodoErrors.NotFound, ct);

    public Task<ProjectAccess> RequireProjectOfCommentAsync(Guid commentId, Permission permission, CancellationToken ct) =>
        RequireProjectAsync(
            dbContext.Projects.Where(p => dbContext.TodoComments.Any(c => c.Id == commentId && c.Todo.ProjectId == p.Id)), permission, CommentErrors.NotFound, ct);

    // Returns a project that the caller can see, whether or not they belong to it.
    public async Task<(Project Project, Role? Role, AppUser User)> RequireVisibleProjectAsync(Guid workspaceId, Guid projectId, CancellationToken ct) =>
        await FindVisibleAsync(dbContext.Projects.Where(p => p.Id == projectId && p.WorkspaceId == workspaceId), ct)
        ?? throw new DomainException(ProjectErrors.NotFound);

    private async Task<ProjectAccess> RequireProjectAsync(IQueryable<Project> projects, Permission permission, DomainError notFound, CancellationToken ct)
    {
        var (project, role, user) = await FindVisibleAsync(projects, ct) ?? throw new DomainException(notFound);

        if (role is null || !PermissionPolicy.Allows(role.Value, permission))
        {
            throw new DomainException(ProjectErrors.Forbidden);
        }

        return new ProjectAccess(project, role.Value, user);
    }

    // Workspace members find all-access projects in a listing, so those are visible before joining.
    private async Task<(Project Project, Role? Role, AppUser User)?> FindVisibleAsync(IQueryable<Project> projects, CancellationToken ct)
    {
        var user = await currentUser.GetAsync(ct);

        var match = await projects
            .Select(p => new
            {
                Project = p,
                Role = p.Users.Where(pu => pu.UserId == user.Id).Select(pu => (Role?)pu.RoleName).FirstOrDefault(),
                IsListed = p.IsAllAccess && dbContext.WorkspaceUsers.Any(wu => wu.WorkspaceId == p.WorkspaceId && wu.UserId == user.Id)
            })
            .FirstOrDefaultAsync(ct);

        return match is null || (match.Role is null && !match.IsListed) ? null : (match.Project, match.Role, user);
    }
}
