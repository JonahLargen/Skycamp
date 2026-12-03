using Skycamp.ApiService.Common.Endpoints;

namespace Skycamp.ApiService.Features.Notifications.GetUnreadNotificationCount;

public sealed class GetUnreadNotificationCountEndpoint
    : MessageEndpointWithoutRequest<GetUnreadNotificationCountResponse, GetUnreadNotificationCountQuery, GetUnreadNotificationCountResult>
{
    public override void Configure()
    {
        Get("/notifications/unread-count");
        Version(1);

        Description(b =>
        {
            b.WithName("GetUnreadNotificationCountV1");
        });

        Summary(s =>
        {
            s.Summary = "Count unread notifications";
            s.Description = "Returns how many of the caller's notifications are unread.";
        });
    }

    public override GetUnreadNotificationCountResponse MapFromResult(GetUnreadNotificationCountResult e)
    {
        return new GetUnreadNotificationCountResponse
        {
            Count = e.Count
        };
    }

    public override GetUnreadNotificationCountQuery MapToMessage()
    {
        return new GetUnreadNotificationCountQuery();
    }
}

public sealed record GetUnreadNotificationCountResponse
{
    public required int Count { get; init; }
}
