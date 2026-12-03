using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Skycamp.ApiService.Data.Identity;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Common.Caching;

public static class CacheTags
{
    // Payloads embed names and avatars of users who are not known before loading, so all profiles share one tag.
    public const string UserProfiles = "user-profiles";

    private static readonly string[] _profileProperties =
    [
        nameof(ApplicationUser.UserName),
        nameof(ApplicationUser.DisplayName),
        nameof(ApplicationUser.Email),
        nameof(ApplicationUser.AvatarUrl)
    ];

    public static string WorkspaceMembers(Guid workspaceId) => $"workspace-members:{workspaceId:N}";

    public static string ProjectMembers(Guid projectId) => $"project-members:{projectId:N}";

    public static string ProjectTodos(Guid projectId) => $"project-todos:{projectId:N}";

    public static string ProjectBoard(Guid projectId) => $"project-board:{projectId:N}";

    // Covers tracked changes only. The contents of deleted projects and workspaces are deleted without being tracked.
    // Any other ExecuteUpdate or ExecuteDelete on these tables would need to invalidate explicitly.
    public static IEnumerable<string> AffectedBy(EntityEntry entry)
    {
        if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            return [];
        }

        return entry.Entity switch
        {
            Workspace workspace when entry.State == EntityState.Deleted => [WorkspaceMembers(workspace.Id)],
            Project project when entry.State == EntityState.Deleted => [ProjectMembers(project.Id), ProjectTodos(project.Id), ProjectBoard(project.Id)],
            WorkspaceUser member => [WorkspaceMembers(member.WorkspaceId)],
            ProjectUser member when HasChanged(entry, nameof(ProjectUser.RoleName)) => [ProjectMembers(member.ProjectId)],
            BoardColumn column => [ProjectBoard(column.ProjectId)],
            Todo todo => [ProjectTodos(todo.ProjectId)],
            ApplicationUser when entry.State != EntityState.Added && _profileProperties.Any(p => HasChanged(entry, p)) => [UserProfiles],
            _ => []
        };
    }

    // Compares values because UserManager marks every property as modified.
    private static bool HasChanged(EntityEntry entry, string property)
    {
        var value = entry.Property(property);

        return entry.State != EntityState.Modified || !Equals(value.OriginalValue, value.CurrentValue);
    }
}
