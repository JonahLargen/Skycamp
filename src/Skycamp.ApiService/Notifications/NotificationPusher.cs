using Microsoft.AspNetCore.SignalR;
using Skycamp.ApiService.Data.Notifications;
using Skycamp.ApiService.Hubs;
using Skycamp.Contracts.Feed;

namespace Skycamp.ApiService.Notifications;

// Called once the notifications are stored. A push that fails is not repeated, because clients load the list as well.
public sealed partial class NotificationPusher(IHubContext<FeedHub, IFeedClient> hubContext, ILogger<NotificationPusher> logger)
{
    public async Task PushAsync(IReadOnlyCollection<Notification> notifications, CancellationToken cancellationToken)
    {
        try
        {
            foreach (var notification in notifications)
            {
                await hubContext.Clients
                    .Group(FeedGroups.User(notification.UserId))
                    .ReceiveNotification(ToMessage(notification))
                    .WaitAsync(cancellationToken);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogFailed(exception, notifications.Count);
        }
    }

    private static NotificationMessage ToMessage(Notification notification) => new()
    {
        Id = notification.Id,
        Type = notification.Type.ToString(),
        WorkspaceId = notification.WorkspaceId,
        ProjectId = notification.ProjectId,
        TodoId = notification.TodoId,
        ActorDisplayName = notification.ActorDisplayName,
        Subject = notification.Subject,
        Detail = notification.Detail,
        CreatedUtc = notification.CreatedUtc
    };

    [LoggerMessage(LogLevel.Warning, "Pushing {Count} notifications stopped")]
    private partial void LogFailed(Exception exception, int count);
}
