namespace Skycamp.Contracts.Events;

[EventType("todo.created.v1")]
public sealed record TodoCreatedEventV1 : ProjectEvent
{
    public required Guid TodoId { get; init; }

    public required string Text { get; init; }

    public string? Notes { get; init; }

    public DateOnly? DueDate { get; init; }

    public string? PrimaryAssigneeId { get; init; }

    public string? PrimaryAssigneeDisplayName { get; init; }
}
