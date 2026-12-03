using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;

namespace Skycamp.ApiService.Features.Notifications.MarkNotificationRead;

public sealed class MarkNotificationReadEndpoint : MessageEndpointWithoutResponse<MarkNotificationReadRequest, MarkNotificationReadCommand>
{
    public override void Configure()
    {
        Post("/notifications/{NotificationId}/read");
        Version(1);

        Description(b =>
        {
            b.WithName("MarkNotificationReadV1");
        });

        Summary(s =>
        {
            s.Summary = "Mark a notification as read";
            s.Description = "Marks one of the caller's notifications as read.";
        });
    }

    public override MarkNotificationReadCommand MapToMessage(MarkNotificationReadRequest r)
    {
        return new MarkNotificationReadCommand
        {
            NotificationId = r.NotificationId
        };
    }
}

public sealed record MarkNotificationReadRequest
{
    [RouteParam]
    public Guid NotificationId { get; init; }
}
