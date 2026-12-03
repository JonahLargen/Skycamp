using Skycamp.Contracts.Events;

namespace Skycamp.Messaging.IntegrationTests.Infrastructure;

internal static class TestEvents
{
    private static readonly DateTime Start = new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

    public static TodoCreatedEventV1 TodoCreated(Guid projectId, string text = "Launch", Guid? workspaceId = null, string? actorId = null, int minute = 0) => new()
    {
        EventId = Guid.CreateVersion7(),
        OccurredUtc = Start.AddMinutes(minute),
        WorkspaceId = workspaceId ?? Guid.NewGuid(),
        ProjectId = projectId,
        ProjectName = "Apollo",
        ActorUserId = actorId,
        ActorDisplayName = "Ada",
        TodoId = Guid.NewGuid(),
        Text = text
    };

    public static TodoMovedEventV1 TodoMoved(Guid projectId, string text, string? actorId, DateTime occurredUtc) => new()
    {
        EventId = Guid.CreateVersion7(),
        OccurredUtc = occurredUtc,
        WorkspaceId = Guid.NewGuid(),
        ProjectId = projectId,
        ProjectName = "Apollo",
        ActorUserId = actorId,
        ActorDisplayName = "Ada",
        TodoId = Guid.NewGuid(),
        Text = text,
        FromColumnId = Guid.NewGuid(),
        FromColumnName = "To do",
        ToColumnId = Guid.NewGuid(),
        ToColumnName = "Review",
        ChangedCompletion = false
    };

    public static ProjectCreatedEventV1 ProjectCreated(Guid workspaceId, Guid projectId, bool isAllAccess = false, string? actorId = null) => new()
    {
        EventId = Guid.CreateVersion7(),
        OccurredUtc = Start,
        WorkspaceId = workspaceId,
        ProjectId = projectId,
        ProjectName = "Apollo",
        ActorUserId = actorId,
        ActorDisplayName = "Ada",
        IsAllAccess = isAllAccess
    };
}
