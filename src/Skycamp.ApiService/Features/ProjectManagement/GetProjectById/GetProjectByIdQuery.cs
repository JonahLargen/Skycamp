using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Caching;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Features.ProjectManagement.GetProjectById;

public sealed record GetProjectByIdQuery : IQuery<GetProjectByIdResult>, ICachedQuery<GetProjectByIdMembers>
{
    public required Guid WorkspaceId { get; init; }
    public required Guid ProjectId { get; init; }

    string ICachedQuery<GetProjectByIdMembers>.CacheKey => ProjectId.ToString("N");

    IReadOnlyList<string> ICachedQuery<GetProjectByIdMembers>.CacheTags => [CacheTags.ProjectMembers(ProjectId), CacheTags.UserProfiles];

    TimeSpan ICachedQuery<GetProjectByIdMembers>.CacheDuration => TimeSpan.FromMinutes(5);
}

public sealed class GetProjectByIdQueryValidator : AbstractValidator<GetProjectByIdQuery>
{
    public GetProjectByIdQueryValidator()
    {
        RuleFor(x => x.WorkspaceId)
            .NotEmpty();

        RuleFor(x => x.ProjectId)
           .NotEmpty();
    }
}

public sealed record GetProjectByIdResult
{
    public required Guid Id { get; init; }
    public required byte[] RowVersion { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public required Role RoleName { get; init; }
    public bool IsAllAccess { get; init; }
    public string? CreateUserId { get; init; }
    public string? CreateUserDisplayName { get; init; }
    public DateTime CreatedUtc { get; init; }
    public DateTime LastUpdatedUtc { get; init; }
    public required decimal Progress { get; set; }
    public DateTime? ArchivedUtc { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public List<GetProjectByIdResultUser> Users { get; set; } = new();
}

public sealed record GetProjectByIdResultUser
{
    public required string Id { get; init; }
    public string? UserName { get; init; }
    public string? DisplayName { get; init; }
    public required Role RoleName { get; init; }
    public string? AvatarUrl { get; init; }
}

// The project itself and the caller's role come with the access check and are never cached.
public sealed record GetProjectByIdMembers
{
    public string? CreateUserDisplayName { get; init; }
    public required List<GetProjectByIdResultUser> Users { get; init; }
}

public sealed class GetProjectByIdQueryHandler(AccessGuard access, QueryCache cache) : IQueryHandler<GetProjectByIdQuery, GetProjectByIdResult>
{
    public async Task<GetProjectByIdResult> ExecuteAsync(GetProjectByIdQuery query, CancellationToken ct = default)
    {
        var (project, role, _) = await access.RequireProjectAsync(query.WorkspaceId, query.ProjectId, Permission.ViewProject, ct);

        var members = await cache.GetAsync<GetProjectByIdQuery, GetProjectByIdMembers>(query, ct);

        return new GetProjectByIdResult
        {
            Id = project.Id,
            RowVersion = project.RowVersion,
            Name = project.Name,
            Description = project.Description,
            RoleName = role,
            IsAllAccess = project.IsAllAccess,
            CreateUserId = project.CreateUserId,
            CreateUserDisplayName = members.CreateUserDisplayName,
            CreatedUtc = project.CreatedUtc,
            LastUpdatedUtc = project.LastUpdatedUtc,
            Progress = project.Progress,
            ArchivedUtc = project.ArchivedUtc,
            StartDate = project.StartDate,
            EndDate = project.EndDate,
            Users = members.Users
        };
    }
}

public sealed class GetProjectByIdMembersLoader(ApplicationDbContext dbContext) : ICachedQueryLoader<GetProjectByIdQuery, GetProjectByIdMembers>
{
    public async Task<GetProjectByIdMembers> LoadAsync(GetProjectByIdQuery query, CancellationToken ct)
    {
        var createUserDisplayName = await dbContext.Projects
            .Where(p => p.Id == query.ProjectId)
            .Select(p => p.CreateUser.DisplayName)
            .FirstOrDefaultAsync(ct);

        var users = await dbContext.ProjectUsers
            .Where(pu => pu.ProjectId == query.ProjectId)
            .OrderBy(pu => pu.User.DisplayName)
            .ThenBy(pu => pu.UserId)
            .Select(pu => new GetProjectByIdResultUser
            {
                Id = pu.User.Id,
                UserName = pu.User.UserName,
                DisplayName = pu.User.DisplayName,
                RoleName = pu.RoleName,
                AvatarUrl = pu.User.AvatarUrl
            })
            .ToListAsync(ct);

        return new GetProjectByIdMembers
        {
            CreateUserDisplayName = createUserDisplayName,
            Users = users
        };
    }
}
