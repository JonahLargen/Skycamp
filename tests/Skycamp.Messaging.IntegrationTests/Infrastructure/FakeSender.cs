using Azure.Messaging.ServiceBus;

namespace Skycamp.Messaging.IntegrationTests.Infrastructure;

internal sealed class FakeSender : ServiceBusSender
{
    private readonly Lock _lock = new();
    private readonly List<ServiceBusMessage> _sent = [];
    private readonly Dictionary<ServiceBusMessageBatch, List<ServiceBusMessage>> _batches = [];

    public Func<ServiceBusMessage, Exception?> Fault { get; set; } = _ => null;

    public Func<ServiceBusMessage, bool> Fits { get; set; } = _ => true;

    public int MaxMessagesPerBatch { get; set; } = 10;

    // Runs after the broker accepted the messages and before the publisher hears about it.
    public Func<Task> AfterSend { get; set; } = () => Task.CompletedTask;

    public int BatchesSent { get; private set; }

    public IReadOnlyList<ServiceBusMessage> Sent
    {
        get
        {
            lock (_lock)
            {
                return [.. _sent];
            }
        }
    }

    public IEnumerable<Guid> SentIds => Sent.Select(m => Guid.Parse(m.MessageId));

    public override ValueTask<ServiceBusMessageBatch> CreateMessageBatchAsync(CancellationToken cancellationToken = default)
    {
        var store = new List<ServiceBusMessage>();
        var batch = ServiceBusModelFactory.ServiceBusMessageBatch(1024, store, null, m => store.Count < MaxMessagesPerBatch && Fits(m));

        lock (_lock)
        {
            _batches.Add(batch, store);
        }

        return ValueTask.FromResult(batch);
    }

    public override Task SendMessagesAsync(ServiceBusMessageBatch messageBatch, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            return SendAsync(_batches[messageBatch], isBatch: true, cancellationToken);
        }
    }

    public override Task SendMessageAsync(ServiceBusMessage message, CancellationToken cancellationToken = default)
    {
        return SendAsync([message], isBatch: false, cancellationToken);
    }

    private Task SendAsync(List<ServiceBusMessage> messages, bool isBatch, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (messages.Select(Fault).FirstOrDefault(e => e is not null) is { } exception)
        {
            return Task.FromException(exception);
        }

        lock (_lock)
        {
            _sent.AddRange(messages);
            BatchesSent += isBatch ? 1 : 0;
        }

        return AfterSend();
    }
}
