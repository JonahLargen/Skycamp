using System.Text.Json.Serialization;

namespace Skycamp.Contracts.Events;

[EventType("workspace.role-changed.v1")]
public sealed record WorkspaceRoleChangedEventV1 : IIntegrationEvent
{
    public required Guid EventId { get; init; }

    public required DateTime OccurredUtc { get; init; }

    public required Guid WorkspaceId { get; init; }

    public required string WorkspaceName { get; init; }

    public string? ActorUserId { get; init; }

    public string? ActorDisplayName { get; init; }

    public required string UserId { get; init; }

    public required string OldRoleName { get; init; }

    public required string NewRoleName { get; init; }

    [JsonIgnore]
    public string PartitionKey => WorkspaceId.ToString("D");
}
