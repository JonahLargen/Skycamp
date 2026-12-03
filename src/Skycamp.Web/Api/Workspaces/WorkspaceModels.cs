namespace Skycamp.Web.Api.Workspaces;

public sealed record WorkspaceItem
{
    public required Guid Id { get; init; }
    public required string Version { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public required string RoleName { get; init; }
    public DateTime CreatedUtc { get; init; }
    public int MemberCount { get; init; }
}

public sealed record WorkspaceMember
{
    public required string UserId { get; init; }
    public string? DisplayName { get; init; }
    public string? Email { get; init; }
    public string? AvatarUrl { get; init; }
    public required string RoleName { get; init; }
    public DateTime JoinedUtc { get; init; }

    public string Name => DisplayName ?? Email ?? "Unknown user";
}

public sealed record WorkspaceRequest(string Name, string? Description);

public sealed record MemberRequest(string UserId, string RoleName);

public sealed record MemberRoleRequest(string RoleName);
