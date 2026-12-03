namespace Skycamp.Web.Components.Members;

public sealed record MemberRow(string UserId, string Name, string? Email, string? AvatarUrl, string RoleName, DateTime? JoinedUtc = null);
