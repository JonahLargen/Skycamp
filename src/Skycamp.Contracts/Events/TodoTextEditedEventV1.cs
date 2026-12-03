namespace Skycamp.Contracts.Events;

[EventType("todo.text-edited.v1")]
public sealed record TodoTextEditedEventV1 : ProjectEvent
{
    public required Guid TodoId { get; init; }

    public required string OldText { get; init; }

    public required string NewText { get; init; }
}
