using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Paging;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Notifications;

namespace Skycamp.ApiService.Features.Notifications.GetNotifications;

public sealed record GetNotificationsQuery : IQuery<GetNotificationsResult>
{
    public bool UnreadOnly { get; init; }
    public int Limit { get; init; } = 20;
    public string? Cursor { get; init; }
}

public sealed class GetNotificationsQueryValidator : AbstractValidator<GetNotificationsQuery>
{
    public GetNotificationsQueryValidator()
    {
        RuleFor(x => x.Limit)
            .InclusiveBetween(1, 100);
    }
}

public sealed record GetNotificationsResult(List<GetNotificationsResultItem> Notifications, string? NextCursor);

public sealed record GetNotificationsResultItem
{
    public required Guid Id { get; init; }
    public required NotificationType Type { get; init; }
    public Guid? WorkspaceId { get; init; }
    public Guid? ProjectId { get; init; }
    public Guid? TodoId { get; init; }
    public string? ActorDisplayName { get; init; }
    public required string Subject { get; init; }
    public string? Detail { get; init; }
    public required DateTime CreatedUtc { get; init; }
    public DateTime? ReadUtc { get; init; }
}

public sealed record GetNotificationsPosition(DateTime CreatedUtc, Guid Id);

public sealed class GetNotificationsQueryHandler(ApplicationDbContext dbContext, ICurrentUser currentUser, CursorProtector cursors)
    : IQueryHandler<GetNotificationsQuery, GetNotificationsResult>
{
    public async Task<GetNotificationsResult> ExecuteAsync(GetNotificationsQuery query, CancellationToken ct = default)
    {
        var user = await currentUser.GetAsync(ct);
        var scope = $"notifications:{user.Id}:{query.UnreadOnly}";
        var position = cursors.Unprotect<GetNotificationsPosition>(scope, query.Cursor);
        var notifications = dbContext.Notifications.Where(n => n.UserId == user.Id);

        if (query.UnreadOnly)
        {
            notifications = notifications.Where(n => n.ReadUtc == null);
        }

        var items = await new Keyset<Notification>()
            .By(n => n.CreatedUtc, position?.CreatedUtc ?? default)
            .By(n => n.Id, position?.Id ?? default)
            .Apply(notifications, isDescending: true, isFirstPage: position is null)
            .Take(query.Limit + 1)
            .Select(n => new GetNotificationsResultItem
            {
                Id = n.Id,
                Type = n.Type,
                WorkspaceId = n.WorkspaceId,
                ProjectId = n.ProjectId,
                TodoId = n.TodoId,
                ActorDisplayName = n.ActorDisplayName,
                Subject = n.Subject,
                Detail = n.Detail,
                CreatedUtc = n.CreatedUtc,
                ReadUtc = n.ReadUtc
            })
            .ToListAsync(ct);

        var page = items.Take(query.Limit).ToList();

        return new GetNotificationsResult(
            page,
            items.Count > page.Count ? cursors.Protect(scope, new GetNotificationsPosition(page[^1].CreatedUtc, page[^1].Id)) : null);
    }
}
