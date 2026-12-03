using Azure.Messaging.ServiceBus;
using Skycamp.ApiService.Messaging;
using Skycamp.Contracts.Events;

namespace Skycamp.ApiService.BackgroundServices;

// Receives one subscription and settles each message by the outcome of its handler. Sessions keep the messages of a
// project in order, including retries: an abandoned message is the next one its session receives.
public abstract partial class IntegrationEventProcessor<TEvent, TConsumer>(
    ServiceBusClient client,
    string subscription,
    IntegrationEventDispatcher<TEvent, TConsumer> dispatcher,
    TimeProvider timeProvider,
    ILogger logger) : BackgroundService
    where TEvent : class, IIntegrationEvent
    where TConsumer : IEventConsumer<TEvent>
{
    private const int MaxErrorPropertyLength = 1024;

    private static readonly TimeSpan _maxRetryDelay = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var processor = client.CreateSessionProcessor(
            MessagingEntities.OutboxTopic,
            subscription,
            new ServiceBusSessionProcessorOptions
            {
                AutoCompleteMessages = false,
                MaxConcurrentSessions = 8,
                MaxConcurrentCallsPerSession = 1,
                // An idle session gives up its slot after this time. With the default of one minute, eight quiet
                // projects would delay the ninth.
                SessionIdleTimeout = TimeSpan.FromSeconds(2)
            });

        processor.ProcessMessageAsync += OnMessageAsync;
        processor.ProcessErrorAsync += OnErrorAsync;

        await processor.StartProcessingAsync(stoppingToken);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
        }

        // Waits for handlers in progress. Their token is signalled, and they abandon what they did not finish.
        await processor.StopProcessingAsync(CancellationToken.None);
    }

    private async Task OnMessageAsync(ProcessSessionMessageEventArgs args)
    {
        var outcome = await dispatcher.DispatchAsync(args.Message, subscription, args.CancellationToken);

        switch (outcome)
        {
            case MessageOutcome.Completed:
                await args.CompleteMessageAsync(args.Message, CancellationToken.None);
                break;

            case MessageOutcome.Rejected rejected:
                LogRejected(args.Message.MessageId, subscription, rejected.Reason, rejected.Description);
                await args.DeadLetterMessageAsync(args.Message, rejected.Reason, Truncate(rejected.Description), CancellationToken.None);
                break;

            case MessageOutcome.Failed failed:
                LogFailed(failed.Exception, args.Message.MessageId, subscription, args.Message.DeliveryCount);
                await DelayRetryAsync(args.Message.DeliveryCount, args.CancellationToken);

                // After MaxDeliveryCount the broker dead letters the message, and the property keeps the cause.
                var properties = new Dictionary<string, object> { ["LastError"] = Truncate(failed.Exception.ToString()) };
                await args.AbandonMessageAsync(args.Message, properties, CancellationToken.None);
                break;
        }
    }

    // The broker redelivers an abandoned message at once, so the pause happens while the session lock is held.
    private async Task DelayRetryAsync(int deliveryCount, CancellationToken cancellationToken)
    {
        var delay = TimeSpan.FromMilliseconds(100 * Math.Pow(2, Math.Clamp(deliveryCount - 1, 0, 10)));

        try
        {
            await Task.Delay(delay < _maxRetryDelay ? delay : _maxRetryDelay, timeProvider, cancellationToken);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private Task OnErrorAsync(ProcessErrorEventArgs args)
    {
        LogProcessorError(args.Exception, subscription, args.ErrorSource);

        return Task.CompletedTask;
    }

    private static string Truncate(string value)
    {
        return value.Length <= MaxErrorPropertyLength ? value : value[..MaxErrorPropertyLength];
    }

    [LoggerMessage(LogLevel.Error, "Message {MessageId} on {Subscription} dead lettered as {Reason}: {Description}")]
    private partial void LogRejected(string messageId, string subscription, string reason, string description);

    [LoggerMessage(LogLevel.Warning, "Handling message {MessageId} on {Subscription} failed on delivery {DeliveryCount}")]
    private partial void LogFailed(Exception exception, string messageId, string subscription, int deliveryCount);

    [LoggerMessage(LogLevel.Error, "Service Bus error on {Subscription} during {ErrorSource}")]
    private partial void LogProcessorError(Exception exception, string subscription, ServiceBusErrorSource errorSource);
}
