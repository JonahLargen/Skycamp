namespace Skycamp.Contracts.Events;

[EventType("project.created.v1")]
public sealed record ProjectCreatedEventV1 : ProjectEvent
{
    public string? Description { get; init; }

    public required bool IsAllAccess { get; init; }
}
