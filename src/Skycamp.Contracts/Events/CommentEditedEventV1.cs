namespace Skycamp.Contracts.Events;

// Leaves out the text, which would otherwise outlive the comment.
[EventType("comment.edited.v1")]
public sealed record CommentEditedEventV1 : ProjectEvent
{
    public required Guid CommentId { get; init; }

    public required Guid TodoId { get; init; }

    public required string TodoText { get; init; }
}
