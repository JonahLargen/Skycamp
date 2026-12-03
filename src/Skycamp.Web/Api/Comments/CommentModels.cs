namespace Skycamp.Web.Api.Comments;

public sealed record CommentItem
{
    public required Guid Id { get; init; }
    public required string Version { get; init; }
    public required string AuthorId { get; init; }
    public string? AuthorDisplayName { get; init; }
    public string? AuthorAvatarUrl { get; init; }
    public required string Body { get; init; }

    // Encoded by the API, which adds the only markup in it.
    public required string BodyHtml { get; init; }
    public DateTime CreatedUtc { get; init; }
    public DateTime? EditedUtc { get; init; }
    public DateTime EditableUntilUtc { get; init; }
    public bool IsDeleted { get; init; }
    public List<CommentMention> Mentions { get; init; } = [];
}

public sealed record CommentMention(string UserId, string? DisplayName);

public sealed record CommentPage(List<CommentItem> Comments, string? NextCursor);

public sealed record CommentRequest(string Body);
