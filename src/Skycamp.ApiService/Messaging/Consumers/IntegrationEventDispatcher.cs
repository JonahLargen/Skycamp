using Azure.Messaging.ServiceBus;
using Skycamp.Contracts.Events;
using Skycamp.Contracts.Serialization;
using System.Diagnostics;
using System.Text.Json;

namespace Skycamp.ApiService.Messaging;

public sealed class IntegrationEventDispatcher<TEvent, TConsumer>(IServiceScopeFactory scopeFactory, MessagingMetrics metrics)
    where TEvent : class, IIntegrationEvent
    where TConsumer : IEventConsumer<TEvent>
{
    public const string UnknownTypeReason = "UnknownEventType";
    public const string MalformedPayloadReason = "MalformedPayload";

    public async Task<MessageOutcome> DispatchAsync(ServiceBusReceivedMessage message, string subscription, CancellationToken cancellationToken)
    {
        using var activity = MessageTracing.StartProcessing(message, subscription);

        var outcome = await GetOutcomeAsync(message, cancellationToken);

        switch (outcome)
        {
            case MessageOutcome.Rejected rejected:
                activity?.SetStatus(ActivityStatusCode.Error, rejected.Reason);
                metrics.Consumed(subscription, "rejected");
                break;

            case MessageOutcome.Failed failed:
                activity?.SetStatus(ActivityStatusCode.Error, failed.Exception.Message);
                activity?.AddException(failed.Exception);
                metrics.Consumed(subscription, "failed");
                break;

            default:
                metrics.Consumed(subscription, "completed");
                break;
        }

        return outcome;
    }

    private async Task<MessageOutcome> GetOutcomeAsync(ServiceBusReceivedMessage message, CancellationToken cancellationToken)
    {
        if (message.Subject is not { } typeName || !IntegrationEventSerializer.IsKnownType(typeName))
        {
            return new MessageOutcome.Rejected(UnknownTypeReason, $"'{message.Subject}' is not a registered event type.");
        }

        IIntegrationEvent integrationEvent;

        try
        {
            integrationEvent = IntegrationEventSerializer.Deserialize(typeName, message.Body);
        }
        catch (JsonException exception)
        {
            return new MessageOutcome.Rejected(MalformedPayloadReason, exception.Message);
        }

        if (integrationEvent is not TEvent typedEvent)
        {
            return new MessageOutcome.Completed();
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();

            await scope.ServiceProvider.GetRequiredService<TConsumer>().HandleAsync(typedEvent, cancellationToken);

            return new MessageOutcome.Completed();
        }
        catch (Exception exception)
        {
            return new MessageOutcome.Failed(exception);
        }
    }
}
