using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Data.Messaging;
using Skycamp.Contracts.Events;

namespace Skycamp.ApiService.Data.ProjectManagement;

public static class ProjectDeletion
{
    // Needs a transaction. The first save checks the versions and locks the projects, along with everything else that is
    // pending. A todo, column or member added meanwhile waits for the lock and then fails on its foreign key.
    public static async Task DeleteProjectsAsync(
        this ApplicationDbContext dbContext, IReadOnlyCollection<Project> projects, string actorId, string? actorDisplayName, DateTime now, CancellationToken ct)
    {
        foreach (var project in projects)
        {
            dbContext.Entry(project).Property(p => p.LastUpdatedUtc).IsModified = true;
        }

        await dbContext.SaveChangesAsync(ct);

        var ids = projects.Select(p => p.Id).ToList();

        var members = (await dbContext.ProjectUsers
            .Where(pu => ids.Contains(pu.ProjectId))
            .Select(pu => new { pu.ProjectId, pu.UserId })
            .ToListAsync(ct))
            .ToLookup(pu => pu.ProjectId, pu => pu.UserId);

        // The database deletes activities along with the projects and comments along with the todos. The cached copies
        // are invalidated for the deleted projects.
        await dbContext.Todos.Where(t => ids.Contains(t.ProjectId)).ExecuteDeleteAsync(ct);
        await dbContext.BoardColumns.Where(c => ids.Contains(c.ProjectId)).ExecuteDeleteAsync(ct);
        await dbContext.ProjectUsers.Where(pu => ids.Contains(pu.ProjectId)).ExecuteDeleteAsync(ct);

        dbContext.OutboxMessages.AddRange(projects.Select(project => OutboxMessage.Create(new ProjectDeletedEventV1
        {
            EventId = Guid.CreateVersion7(),
            OccurredUtc = now,
            WorkspaceId = project.WorkspaceId,
            ProjectId = project.Id,
            ProjectName = project.Name,
            ActorUserId = actorId,
            ActorDisplayName = actorDisplayName,
            IsAllAccess = project.IsAllAccess,
            MemberUserIds = [.. members[project.Id]]
        })));

        dbContext.Projects.RemoveRange(projects);

        await dbContext.SaveChangesAsync(ct);
    }
}
