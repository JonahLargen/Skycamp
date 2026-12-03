using Skycamp.Contracts.Events;

namespace Skycamp.ApiService.Tests.Messaging;

internal static class TestEvents
{
    public static TodoDeletedEventV1 TodoDeleted() => new()
    {
        EventId = Guid.CreateVersion7(),
        OccurredUtc = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc),
        WorkspaceId = Guid.NewGuid(),
        ProjectId = Guid.NewGuid(),
        ProjectName = "Apollo",
        TodoId = Guid.NewGuid(),
        Text = "Launch"
    };
}
