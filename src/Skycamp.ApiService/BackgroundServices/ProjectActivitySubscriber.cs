using Azure.Messaging.ServiceBus;
using Skycamp.ApiService.Messaging;
using Skycamp.Contracts.Events;

namespace Skycamp.ApiService.BackgroundServices;

public sealed class ProjectActivitySubscriber(
    ServiceBusClient client,
    IntegrationEventDispatcher<ProjectEvent, ProjectActivityRecorder> dispatcher,
    TimeProvider timeProvider,
    ILogger<ProjectActivitySubscriber> logger)
    : IntegrationEventProcessor<ProjectEvent, ProjectActivityRecorder>(client, MessagingEntities.ActivitySubscription, dispatcher, timeProvider, logger);
