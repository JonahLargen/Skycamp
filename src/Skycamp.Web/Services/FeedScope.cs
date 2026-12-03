namespace Skycamp.Web.Services;

// What a feed connection listens to, as the hub method that joins it.
public sealed record FeedScope(string Method, object[] Arguments)
{
    public static FeedScope Notifications { get; } = new("JoinNotifications", []);

    public static FeedScope Workspace(Guid workspaceId) => new("JoinWorkspace", [workspaceId]);

    public static FeedScope Project(Guid projectId) => new("JoinProject", [projectId]);
}
