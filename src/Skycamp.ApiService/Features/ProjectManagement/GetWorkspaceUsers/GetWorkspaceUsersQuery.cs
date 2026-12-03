using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Caching;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Features.ProjectManagement.GetWorkspaceUsers;

public sealed record GetWorkspaceUsersQuery : IQuery<GetWorkspaceUsersResult>, ICachedQuery<GetWorkspaceUsersResult>
{
    public required Guid WorkspaceId { get; init; }

    string ICachedQuery<GetWorkspaceUsersResult>.CacheKey => WorkspaceId.ToString("N");

    IReadOnlyList<string> ICachedQuery<GetWorkspaceUsersResult>.CacheTags => [CacheTags.WorkspaceMembers(WorkspaceId), CacheTags.UserProfiles];

    TimeSpan ICachedQuery<GetWorkspaceUsersResult>.CacheDuration => TimeSpan.FromMinutes(5);
}

public sealed class GetWorkspaceUsersQueryValidator : AbstractValidator<GetWorkspaceUsersQuery>
{
    public GetWorkspaceUsersQueryValidator()
    {
        RuleFor(x => x.WorkspaceId)
            .NotEmpty();
    }
}

public sealed record GetWorkspaceUsersResult
{
    public List<GetWorkspaceUsersResultUser> Users { get; init; } = [];
}

public sealed record GetWorkspaceUsersResultUser
{
    public required string UserId { get; init; }
    public string? UserName { get; init; }
    public string? DisplayName { get; init; }
    public string? Email { get; init; }
    public string? AvatarUrl { get; init; }
    public required Role RoleName { get; init; }
    public DateTime JoinedUtc { get; init; }
}

public sealed class GetWorkspaceUsersQueryHandler(AccessGuard access, QueryCache cache) : IQueryHandler<GetWorkspaceUsersQuery, GetWorkspaceUsersResult>
{
    public async Task<GetWorkspaceUsersResult> ExecuteAsync(GetWorkspaceUsersQuery query, CancellationToken ct = default)
    {
        await access.RequireWorkspaceAsync(query.WorkspaceId, Permission.ViewWorkspace, ct);

        return await cache.GetAsync<GetWorkspaceUsersQuery, GetWorkspaceUsersResult>(query, ct);
    }
}

public sealed class GetWorkspaceUsersLoader(ApplicationDbContext dbContext) : ICachedQueryLoader<GetWorkspaceUsersQuery, GetWorkspaceUsersResult>
{
    public async Task<GetWorkspaceUsersResult> LoadAsync(GetWorkspaceUsersQuery query, CancellationToken ct)
    {
        var users = await dbContext.WorkspaceUsers
            .Where(wu => wu.WorkspaceId == query.WorkspaceId)
            .OrderBy(wu => wu.RoleName)
            .ThenBy(wu => wu.User.DisplayName)
            .ThenBy(wu => wu.UserId)
            .Select(wu => new GetWorkspaceUsersResultUser
            {
                UserId = wu.UserId,
                UserName = wu.User.UserName,
                DisplayName = wu.User.DisplayName,
                Email = wu.User.Email,
                AvatarUrl = wu.User.AvatarUrl,
                RoleName = wu.RoleName,
                JoinedUtc = wu.JoinedUtc
            })
            .ToListAsync(ct);

        return new GetWorkspaceUsersResult
        {
            Users = users
        };
    }
}
