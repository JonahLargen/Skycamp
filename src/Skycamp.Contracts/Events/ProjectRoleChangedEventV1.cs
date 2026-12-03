namespace Skycamp.Contracts.Events;

[EventType("project.role-changed.v1")]
public sealed record ProjectRoleChangedEventV1 : ProjectEvent
{
    public required string UserId { get; init; }

    public string? UserDisplayName { get; init; }

    public required string OldRoleName { get; init; }

    public required string NewRoleName { get; init; }
}
