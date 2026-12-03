namespace Skycamp.Contracts.Events;

// Published for every move of a card, including one within a column. A move into or out of the done column is also
// published as todo.completed or todo.uncompleted.
[EventType("todo.moved.v1")]
public sealed record TodoMovedEventV1 : ProjectEvent
{
    public required Guid TodoId { get; init; }

    public required string Text { get; init; }

    public required Guid FromColumnId { get; init; }

    public required string FromColumnName { get; init; }

    public required Guid ToColumnId { get; init; }

    public required string ToColumnName { get; init; }

    public required bool ChangedCompletion { get; init; }
}
