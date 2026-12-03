using Azure.Messaging.ServiceBus;
using Skycamp.ApiService.Messaging;
using Skycamp.Contracts.Events;

namespace Skycamp.ApiService.BackgroundServices;

public sealed class FeedSubscriber(
    ServiceBusClient client,
    IntegrationEventDispatcher<ProjectEvent, FeedBroadcaster> dispatcher,
    TimeProvider timeProvider,
    ILogger<FeedSubscriber> logger)
    : IntegrationEventProcessor<ProjectEvent, FeedBroadcaster>(client, MessagingEntities.FeedSubscription, dispatcher, timeProvider, logger);
