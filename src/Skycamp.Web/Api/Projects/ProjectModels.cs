namespace Skycamp.Web.Api.Projects;

public enum ProjectStatus
{
    Active,
    Archived,
    All
}

public enum ProjectSort
{
    Default,
    Name,
    LastUpdated,
    EndDate,
    Created
}

public sealed record ProjectQuery
{
    public ProjectStatus Status { get; init; }
    public bool FavoritesOnly { get; init; }
    public string? Search { get; init; }
    public ProjectSort Sort { get; init; }
}

public interface IProjectSchedule
{
    decimal Progress { get; }
    DateOnly? StartDate { get; }
    DateOnly? EndDate { get; }
    DateTime? ArchivedUtc { get; }
}

public sealed record ProjectItem : IProjectSchedule
{
    public required Guid Id { get; init; }
    public required string Version { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public required string RoleName { get; init; }
    public bool IsAllAccess { get; init; }
    public DateTime LastUpdatedUtc { get; init; }
    public decimal Progress { get; init; }
    public DateTime? ArchivedUtc { get; init; }
    public DateOnly? StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
    public bool IsFavorite { get; init; }
    public List<ProjectMember> Users { get; init; } = [];
}

public sealed record ProjectDetails : IProjectSchedule
{
    public required Guid Id { get; init; }
    public required string Version { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public required string RoleName { get; init; }
    public bool IsAllAccess { get; init; }
    public string? CreateUserDisplayName { get; init; }
    public DateTime CreatedUtc { get; init; }
    public DateTime LastUpdatedUtc { get; init; }
    public decimal Progress { get; init; }
    public DateTime? ArchivedUtc { get; init; }
    public DateOnly? StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
    public List<ProjectMember> Users { get; init; } = [];
}

public sealed record ProjectMember
{
    public required string Id { get; init; }
    public string? DisplayName { get; init; }
    public required string RoleName { get; init; }
    public string? AvatarUrl { get; init; }

    public string Name => DisplayName ?? "Unknown user";
}

public sealed record AllAccessProject
{
    public required Guid Id { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public decimal Progress { get; init; }
    public DateTime? ArchivedUtc { get; init; }
}

public sealed record ProjectRequest(string Name, string? Description, bool IsAllAccess);

public sealed record ProjectDatesRequest(DateOnly StartDate, DateOnly EndDate);

public sealed record ProjectProgressRequest(decimal Progress);
