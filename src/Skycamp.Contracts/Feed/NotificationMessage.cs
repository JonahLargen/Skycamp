namespace Skycamp.Contracts.Feed;

// Delivery is best effort. The list of notifications in the API is complete.
public sealed record NotificationMessage
{
    public required Guid Id { get; init; }

    public required string Type { get; init; }

    public Guid? WorkspaceId { get; init; }

    public Guid? ProjectId { get; init; }

    public Guid? TodoId { get; init; }

    public string? ActorDisplayName { get; init; }

    public required string Subject { get; init; }

    public string? Detail { get; init; }

    public required DateTime CreatedUtc { get; init; }
}
