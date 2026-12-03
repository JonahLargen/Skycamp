namespace Skycamp.Contracts.Feed;

public interface IFeedClient
{
    Task ReceiveEvent(FeedMessage message);

    Task ReceiveNotification(NotificationMessage message);
}
