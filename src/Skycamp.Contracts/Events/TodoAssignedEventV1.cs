namespace Skycamp.Contracts.Events;

// Published when an existing todo gets another assignee. The first assignee is part of todo.created.
[EventType("todo.assigned.v1")]
public sealed record TodoAssignedEventV1 : ProjectEvent
{
    public required Guid TodoId { get; init; }

    public required string Text { get; init; }

    public string? OldAssigneeId { get; init; }

    public required string AssigneeId { get; init; }

    public string? AssigneeDisplayName { get; init; }
}
