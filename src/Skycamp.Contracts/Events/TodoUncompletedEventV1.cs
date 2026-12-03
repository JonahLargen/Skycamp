namespace Skycamp.Contracts.Events;

[EventType("todo.uncompleted.v1")]
public sealed record TodoUncompletedEventV1 : ProjectEvent
{
    public required Guid TodoId { get; init; }

    public required string Text { get; init; }
}
