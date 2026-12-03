namespace Skycamp.ApiService.Messaging;

public static class MessagingEntities
{
    public const string OutboxTopic = "outbox";
    public const string FeedSubscription = "outbox-subscription-feed";
    public const string ActivitySubscription = "outbox-subscription-activity";
}
