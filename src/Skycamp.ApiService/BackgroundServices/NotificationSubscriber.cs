using Azure.Messaging.ServiceBus;
using Skycamp.ApiService.Messaging;
using Skycamp.Contracts.Events;

namespace Skycamp.ApiService.BackgroundServices;

public sealed class NotificationSubscriber(
    ServiceBusClient client,
    IntegrationEventDispatcher<IIntegrationEvent, NotificationRecorder> dispatcher,
    TimeProvider timeProvider,
    ILogger<NotificationSubscriber> logger)
    : IntegrationEventProcessor<IIntegrationEvent, NotificationRecorder>(client, MessagingEntities.NotificationSubscription, dispatcher, timeProvider, logger);
