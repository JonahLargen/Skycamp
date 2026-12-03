namespace Skycamp.Contracts.Events;

public interface IIntegrationEvent
{
    // Identifies one occurrence. It is also the broker MessageId, so consumers deduplicate on it.
    Guid EventId { get; }

    DateTime OccurredUtc { get; }

    // Events that share a key are published in the order they were stored.
    string PartitionKey { get; }
}
