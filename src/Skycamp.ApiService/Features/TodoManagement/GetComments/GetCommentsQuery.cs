using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Skycamp.ApiService.Common.Comments;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Paging;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Features.TodoManagement.GetComments;

public sealed record GetCommentsQuery : IQuery<GetCommentsResult>
{
    public required Guid TodoId { get; init; }
    public int Limit { get; init; } = 50;
    public string? Cursor { get; init; }
}

public sealed class GetCommentsQueryValidator : AbstractValidator<GetCommentsQuery>
{
    public GetCommentsQueryValidator()
    {
        RuleFor(x => x.TodoId)
            .NotEmpty();

        RuleFor(x => x.Limit)
            .InclusiveBetween(1, 100);
    }
}

public sealed record GetCommentsResult(List<GetCommentsResultItem> Comments, TimeSpan EditWindow, string? NextCursor);

public sealed record GetCommentsResultItem
{
    public required Guid Id { get; init; }
    public required byte[] RowVersion { get; init; }
    public required string AuthorId { get; init; }
    public string? AuthorDisplayName { get; init; }
    public string? AuthorAvatarUrl { get; init; }
    public required string Body { get; init; }
    public required DateTime CreatedUtc { get; init; }
    public DateTime? EditedUtc { get; init; }
    public DateTime? DeletedUtc { get; init; }
    public required List<GetCommentsResultMention> Mentions { get; init; }
}

public sealed record GetCommentsResultMention(string UserId, string? DisplayName);

public sealed record GetCommentsPosition(DateTime CreatedUtc, Guid Id);

public sealed class GetCommentsQueryHandler(
    ApplicationDbContext dbContext,
    AccessGuard access,
    CursorProtector cursors,
    IOptions<CommentOptions> options) : IQueryHandler<GetCommentsQuery, GetCommentsResult>
{
    public async Task<GetCommentsResult> ExecuteAsync(GetCommentsQuery query, CancellationToken ct = default)
    {
        await access.RequireProjectOfTodoAsync(query.TodoId, Permission.ViewProject, ct);

        var scope = $"comments:{query.TodoId:N}";
        var position = cursors.Unprotect<GetCommentsPosition>(scope, query.Cursor);

        var comments = await new Keyset<TodoComment>()
            .By(c => c.CreatedUtc, position?.CreatedUtc ?? default)
            .By(c => c.Id, position?.Id ?? default)
            .Apply(dbContext.TodoComments.Where(c => c.TodoId == query.TodoId), isDescending: false, isFirstPage: position is null)
            .Take(query.Limit + 1)
            .Select(c => new GetCommentsResultItem
            {
                Id = c.Id,
                RowVersion = c.RowVersion,
                AuthorId = c.AuthorId,
                AuthorDisplayName = c.Author.DisplayName,
                AuthorAvatarUrl = c.Author.AvatarUrl,
                Body = c.Body,
                CreatedUtc = c.CreatedUtc,
                EditedUtc = c.EditedUtc,
                DeletedUtc = c.DeletedUtc,
                Mentions = c.Mentions.Select(m => new GetCommentsResultMention(m.UserId, m.User.DisplayName)).ToList()
            })
            .AsSingleQuery()
            .ToListAsync(ct);

        var page = comments.Take(query.Limit).ToList();

        return new GetCommentsResult(
            page,
            options.Value.EditWindow,
            comments.Count > page.Count ? cursors.Protect(scope, new GetCommentsPosition(page[^1].CreatedUtc, page[^1].Id)) : null);
    }
}
