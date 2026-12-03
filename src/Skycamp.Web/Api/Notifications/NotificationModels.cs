using Skycamp.Contracts.Feed;

namespace Skycamp.Web.Api.Notifications;

public sealed record NotificationItem
{
    public required Guid Id { get; init; }
    public required string Type { get; init; }
    public Guid? WorkspaceId { get; init; }
    public Guid? ProjectId { get; init; }
    public Guid? TodoId { get; init; }
    public string? ActorDisplayName { get; init; }
    public required string Subject { get; init; }
    public string? Detail { get; init; }
    public DateTime CreatedUtc { get; init; }
    public bool IsRead { get; init; }

    public static NotificationItem From(NotificationMessage message) => new()
    {
        Id = message.Id,
        Type = message.Type,
        WorkspaceId = message.WorkspaceId,
        ProjectId = message.ProjectId,
        TodoId = message.TodoId,
        ActorDisplayName = message.ActorDisplayName,
        Subject = message.Subject,
        Detail = message.Detail,
        CreatedUtc = message.CreatedUtc
    };
}

public sealed record NotificationPage(List<NotificationItem> Notifications, string? NextCursor);

public sealed record NotificationPreferences(string? TimeZoneId, List<NotificationPreference> Types);

public sealed record NotificationPreference(string Type, bool IsEnabled);

public sealed record NotificationPreferencesRequest(string? TimeZoneId, IReadOnlyList<string> DisabledTypes);

public sealed record UnreadCountResponse(int Count);
