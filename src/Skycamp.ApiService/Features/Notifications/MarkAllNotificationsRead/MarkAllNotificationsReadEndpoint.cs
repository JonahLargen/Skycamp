using Skycamp.ApiService.Common.Endpoints;

namespace Skycamp.ApiService.Features.Notifications.MarkAllNotificationsRead;

public sealed class MarkAllNotificationsReadEndpoint
    : MessageEndpointWithoutRequest<MarkAllNotificationsReadResponse, MarkAllNotificationsReadCommand, MarkAllNotificationsReadResult>
{
    public override void Configure()
    {
        Post("/notifications/read-all");
        Version(1);

        Description(b =>
        {
            b.WithName("MarkAllNotificationsReadV1");
        });

        Summary(s =>
        {
            s.Summary = "Mark all notifications as read";
            s.Description = "Marks every unread notification of the caller as read and returns how many there were.";
        });
    }

    public override MarkAllNotificationsReadResponse MapFromResult(MarkAllNotificationsReadResult e)
    {
        return new MarkAllNotificationsReadResponse
        {
            Count = e.Count
        };
    }

    public override MarkAllNotificationsReadCommand MapToMessage()
    {
        return new MarkAllNotificationsReadCommand();
    }
}

public sealed record MarkAllNotificationsReadResponse
{
    public required int Count { get; init; }
}
