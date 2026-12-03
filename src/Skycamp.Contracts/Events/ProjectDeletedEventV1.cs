namespace Skycamp.Contracts.Events;

[EventType("project.deleted.v1")]
public sealed record ProjectDeletedEventV1 : ProjectEvent
{
    public required bool IsAllAccess { get; init; }

    // The memberships are gone by the time anyone handles this.
    public required IReadOnlyList<string> MemberUserIds { get; init; }
}
