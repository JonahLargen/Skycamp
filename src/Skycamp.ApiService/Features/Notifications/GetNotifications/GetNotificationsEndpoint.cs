using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;

namespace Skycamp.ApiService.Features.Notifications.GetNotifications;

public sealed class GetNotificationsEndpoint : MessageEndpoint<GetNotificationsRequest, GetNotificationsResponse, GetNotificationsQuery, GetNotificationsResult>
{
    public override void Configure()
    {
        Get("/notifications");
        Version(1);

        Description(b =>
        {
            b.WithName("GetNotificationsV1");
        });

        Summary(s =>
        {
            s.Summary = "Get notifications";
            s.Description = "Retrieves the caller's notifications, latest first, one page at a time.";
        });
    }

    public override GetNotificationsResponse MapFromResult(GetNotificationsResult e)
    {
        return new GetNotificationsResponse
        {
            NextCursor = e.NextCursor,
            Notifications = e.Notifications.Select(n => new GetNotificationsResponseItem
            {
                Id = n.Id,
                Type = n.Type.ToString(),
                WorkspaceId = n.WorkspaceId,
                ProjectId = n.ProjectId,
                TodoId = n.TodoId,
                ActorDisplayName = n.ActorDisplayName,
                Subject = n.Subject,
                Detail = n.Detail,
                CreatedUtc = n.CreatedUtc,
                IsRead = n.ReadUtc is not null
            }).ToList()
        };
    }

    public override GetNotificationsQuery MapToMessage(GetNotificationsRequest r)
    {
        return new GetNotificationsQuery
        {
            UnreadOnly = r.UnreadOnly ?? false,
            Limit = r.Limit ?? 20,
            Cursor = r.Cursor
        };
    }
}

public sealed record GetNotificationsRequest
{
    public bool? UnreadOnly { get; init; }
    public int? Limit { get; init; }
    public string? Cursor { get; init; }
}

public sealed record GetNotificationsResponse
{
    public required List<GetNotificationsResponseItem> Notifications { get; init; }
    public string? NextCursor { get; init; }
}

public sealed record GetNotificationsResponseItem
{
    public required Guid Id { get; init; }
    public required string Type { get; init; }
    public Guid? WorkspaceId { get; init; }
    public Guid? ProjectId { get; init; }
    public Guid? TodoId { get; init; }
    public string? ActorDisplayName { get; init; }
    public required string Subject { get; init; }
    public string? Detail { get; init; }
    public required DateTime CreatedUtc { get; init; }
    public required bool IsRead { get; init; }
}
