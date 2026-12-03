using Microsoft.EntityFrameworkCore;

namespace Skycamp.ApiService.Data.ProjectManagement;

// Serializes membership changes within a workspace or project for the rest of the current transaction. Without
// this, two owners leaving at the same time would each see the other as the remaining owner.
public static class MembershipLock
{
    public static Task LockWorkspaceMembersAsync(this ApplicationDbContext dbContext, Guid workspaceId, CancellationToken ct)
    {
        return dbContext.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM projectmgmt.Workspaces WITH (UPDLOCK, ROWLOCK) WHERE Id = {workspaceId}", ct);
    }

    public static Task LockProjectMembersAsync(this ApplicationDbContext dbContext, Guid projectId, CancellationToken ct)
    {
        return dbContext.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM projectmgmt.Projects WITH (UPDLOCK, ROWLOCK) WHERE Id = {projectId}", ct);
    }

    // Reads a column outside the WorkspaceId index. Otherwise only the index entries would be locked, and
    // LockProjectMembersAsync locks the rows.
    public static Task LockMembersOfAllProjectsAsync(this ApplicationDbContext dbContext, Guid workspaceId, CancellationToken ct)
    {
        return dbContext.Database.ExecuteSqlAsync(
            $"SELECT RowVersion FROM projectmgmt.Projects WITH (UPDLOCK, ROWLOCK) WHERE WorkspaceId = {workspaceId}", ct);
    }
}
