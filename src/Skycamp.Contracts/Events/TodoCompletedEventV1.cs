namespace Skycamp.Contracts.Events;

[EventType("todo.completed.v1")]
public sealed record TodoCompletedEventV1 : ProjectEvent
{
    public required Guid TodoId { get; init; }

    public required string Text { get; init; }
}
