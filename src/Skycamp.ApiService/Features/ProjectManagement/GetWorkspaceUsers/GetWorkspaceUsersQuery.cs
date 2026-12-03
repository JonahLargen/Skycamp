using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Features.ProjectManagement.GetWorkspaceUsers;

public sealed record GetWorkspaceUsersQuery : IQuery<GetWorkspaceUsersResult>
{
    public required Guid WorkspaceId { get; init; }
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

public sealed class GetWorkspaceUsersQueryHandler(ApplicationDbContext dbContext, AccessGuard access) : IQueryHandler<GetWorkspaceUsersQuery, GetWorkspaceUsersResult>
{
    public async Task<GetWorkspaceUsersResult> ExecuteAsync(GetWorkspaceUsersQuery query, CancellationToken ct = default)
    {
        var (workspace, _, _) = await access.RequireWorkspaceAsync(query.WorkspaceId, Permission.ViewWorkspace, ct);

        var users = await dbContext.WorkspaceUsers
            .Where(wu => wu.WorkspaceId == workspace.Id)
            .OrderBy(wu => wu.RoleName)
            .ThenBy(wu => wu.User.DisplayName)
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
