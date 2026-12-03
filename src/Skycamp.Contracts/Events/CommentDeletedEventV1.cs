namespace Skycamp.Contracts.Events;

// Leaves out the text, which would otherwise outlive the comment.
[EventType("comment.deleted.v1")]
public sealed record CommentDeletedEventV1 : ProjectEvent
{
    public required Guid CommentId { get; init; }

    public required Guid TodoId { get; init; }

    public required string TodoText { get; init; }
}
