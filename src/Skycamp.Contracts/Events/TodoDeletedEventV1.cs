namespace Skycamp.Contracts.Events;

[EventType("todo.deleted.v1")]
public sealed record TodoDeletedEventV1 : ProjectEvent
{
    public required Guid TodoId { get; init; }

    public required string Text { get; init; }
}
