namespace Skycamp.Web.Api.Activities;

public sealed record ActivityItem
{
    public required Guid Id { get; init; }
    public required string UserName { get; init; }
    public string? UserAvatar { get; init; }
    public required string Description { get; init; }
    public required string ActivityType { get; init; }
    public DateTime Timestamp { get; init; }
}

public sealed record ActivityPage(List<ActivityItem> Activities, string? NextCursor);
