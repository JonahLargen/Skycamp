using System.Diagnostics.Metrics;

namespace Skycamp.ApiService.Messaging;

public sealed class MessagingMetrics
{
    public const string MeterName = "Skycamp.ApiService.Messaging";

    private readonly Counter<long> _published;
    private readonly Counter<long> _failed;
    private readonly Counter<long> _deadLettered;
    private readonly Counter<long> _consumed;
    private readonly TimeProvider _timeProvider;

    private OutboxBacklog? _backlog;

    public MessagingMetrics(IMeterFactory meterFactory, TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;

        var meter = meterFactory.Create(MeterName);

        _published = meter.CreateCounter<long>("skycamp.outbox.published", "{message}", "Messages accepted by the broker.");
        _failed = meter.CreateCounter<long>("skycamp.outbox.failed", "{attempt}", "Publish attempts that failed, per message.");
        _deadLettered = meter.CreateCounter<long>("skycamp.outbox.dead_lettered", "{message}", "Messages the publisher gave up on.");
        _consumed = meter.CreateCounter<long>("skycamp.consumer.messages", "{message}", "Messages handled by a consumer, by outcome.");

        meter.CreateObservableGauge("skycamp.outbox.depth", ObserveDepth, "{message}", "Messages waiting to be published.");
        meter.CreateObservableGauge("skycamp.outbox.oldest_age", ObserveOldestAge, "s", "Age of the oldest message waiting to be published.");
    }

    public void Published(int count) => _published.Add(count);

    public void Failed(int count, string reason) => _failed.Add(count, new KeyValuePair<string, object?>("reason", reason));

    public void DeadLettered(string type) => _deadLettered.Add(1, new KeyValuePair<string, object?>("messaging.message.type", type));

    public void Consumed(string subscription, string outcome) => _consumed.Add(
        1,
        new KeyValuePair<string, object?>("messaging.destination.subscription.name", subscription),
        new KeyValuePair<string, object?>("outcome", outcome));

    public void RecordBacklog(OutboxBacklog backlog) => Volatile.Write(ref _backlog, backlog);

    private IEnumerable<Measurement<long>> ObserveDepth()
    {
        return Volatile.Read(ref _backlog) is { } backlog ? [new Measurement<long>(backlog.Depth)] : [];
    }

    // Computed on observation so that the age keeps growing between polls.
    private IEnumerable<Measurement<double>> ObserveOldestAge()
    {
        return Volatile.Read(ref _backlog) is { } backlog ? [new Measurement<double>(backlog.GetAge(_timeProvider).TotalSeconds)] : [];
    }
}
