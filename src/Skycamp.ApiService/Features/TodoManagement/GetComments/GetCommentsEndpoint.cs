using FastEndpoints;
using Skycamp.ApiService.Common.Comments;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Http;

namespace Skycamp.ApiService.Features.TodoManagement.GetComments;

public sealed class GetCommentsEndpoint : MessageEndpoint<GetCommentsRequest, GetCommentsResponse, GetCommentsQuery, GetCommentsResult>
{
    public override void Configure()
    {
        Get("/todomanagement/todos/{TodoId}/comments");
        Version(1);

        Description(b =>
        {
            b.WithName("GetCommentsV1");
        });

        Summary(s =>
        {
            s.Summary = "Get the comments of a todo";
            s.Description = "Retrieves comments, oldest first, one page at a time. The HTML is encoded and safe to insert. Deleted comments have no text.";
        });
    }

    public override GetCommentsResponse MapFromResult(GetCommentsResult e)
    {
        return new GetCommentsResponse
        {
            NextCursor = e.NextCursor,
            Comments = e.Comments.Select(c => new GetCommentsResponseItem
            {
                Id = c.Id,
                Version = EntityVersion.Format(c.RowVersion),
                AuthorId = c.AuthorId,
                AuthorDisplayName = c.AuthorDisplayName,
                AuthorAvatarUrl = c.AuthorAvatarUrl,
                Body = c.Body,
                BodyHtml = CommentMarkup.ToHtml(c.Body, c.Mentions.ToDictionary(m => m.UserId, m => m.DisplayName ?? "Unknown User", StringComparer.Ordinal)),
                CreatedUtc = c.CreatedUtc,
                EditedUtc = c.EditedUtc,
                EditableUntilUtc = c.CreatedUtc + e.EditWindow,
                IsDeleted = c.DeletedUtc is not null,
                Mentions = c.Mentions.Select(m => new GetCommentsResponseMention { UserId = m.UserId, DisplayName = m.DisplayName }).ToList()
            }).ToList()
        };
    }

    public override GetCommentsQuery MapToMessage(GetCommentsRequest r)
    {
        return new GetCommentsQuery
        {
            TodoId = r.TodoId,
            Limit = r.Limit ?? 50,
            Cursor = r.Cursor
        };
    }
}

public sealed record GetCommentsRequest
{
    public Guid TodoId { get; init; }
    public int? Limit { get; init; }
    public string? Cursor { get; init; }
}

public sealed record GetCommentsResponse
{
    public required List<GetCommentsResponseItem> Comments { get; init; }
    public string? NextCursor { get; init; }
}

public sealed record GetCommentsResponseItem
{
    public required Guid Id { get; init; }
    public required string Version { get; init; }
    public required string AuthorId { get; init; }
    public string? AuthorDisplayName { get; init; }
    public string? AuthorAvatarUrl { get; init; }
    public required string Body { get; init; }
    public required string BodyHtml { get; init; }
    public required DateTime CreatedUtc { get; init; }
    public DateTime? EditedUtc { get; init; }
    public required DateTime EditableUntilUtc { get; init; }
    public required bool IsDeleted { get; init; }
    public required List<GetCommentsResponseMention> Mentions { get; init; }
}

public sealed record GetCommentsResponseMention
{
    public required string UserId { get; init; }
    public string? DisplayName { get; init; }
}
