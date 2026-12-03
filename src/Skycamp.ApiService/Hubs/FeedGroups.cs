namespace Skycamp.ApiService.Hubs;

// A group holds the connections of one user, which lets the sender leave out users who lost access.
public static class FeedGroups
{
    public static string Project(Guid projectId, string userId) => $"project:{projectId:N}:{userId}";

    public static string User(string userId) => $"user:{userId}";

    public static string Workspace(Guid workspaceId, string userId) => $"workspace:{workspaceId:N}:{userId}";
}
