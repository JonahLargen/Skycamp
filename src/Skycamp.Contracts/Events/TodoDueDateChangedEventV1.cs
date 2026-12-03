namespace Skycamp.Contracts.Events;

[EventType("todo.due-date-changed.v1")]
public sealed record TodoDueDateChangedEventV1 : ProjectEvent
{
    public required Guid TodoId { get; init; }

    public required string Text { get; init; }

    public DateOnly? OldDueDate { get; init; }

    public DateOnly? NewDueDate { get; init; }
}
