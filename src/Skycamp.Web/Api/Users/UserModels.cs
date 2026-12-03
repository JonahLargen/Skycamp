namespace Skycamp.Web.Api.Users;

public sealed record SyncUserRequest
{
    public required string LoginProvider { get; init; }
    public required string ProviderKey { get; init; }
    public string? Email { get; init; }
    public bool EmailVerified { get; init; }
    public string? DisplayName { get; init; }
    public string? AvatarUrl { get; init; }
}

public sealed record SyncUserResponse
{
    public required string UserId { get; init; }
    public required List<string> Roles { get; init; }
}

public sealed record UserProfile
{
    public required string Id { get; init; }
    public string? DisplayName { get; init; }
    public string? Email { get; init; }
    public string? AvatarUrl { get; init; }
    public DateTime CreatedUtc { get; init; }

    public string Name => DisplayName ?? Email ?? "Unknown user";
}
