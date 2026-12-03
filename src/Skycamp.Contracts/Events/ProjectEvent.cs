using System.Text.Json.Serialization;

namespace Skycamp.Contracts.Events;

public abstract record ProjectEvent : IIntegrationEvent
{
    public required Guid EventId { get; init; }

    public required DateTime OccurredUtc { get; init; }

    public required Guid WorkspaceId { get; init; }

    public required Guid ProjectId { get; init; }

    public required string ProjectName { get; init; }

    public string? ActorUserId { get; init; }

    public string? ActorDisplayName { get; init; }

    [JsonIgnore]
    public string PartitionKey => ProjectId.ToString("D");
}
