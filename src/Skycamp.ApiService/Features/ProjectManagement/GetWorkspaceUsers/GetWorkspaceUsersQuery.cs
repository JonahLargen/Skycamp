using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;

namespace Skycamp.ApiService.Features.ProjectManagement.GetWorkspaceUsers;

public sealed record GetWorkspaceUsersQuery : IQuery<GetWorkspaceUsersResult>
{
    public required Guid WorkspaceId { get; init; }
    public required string UserName { get; init; }
}

public sealed class GetWorkspaceUsersQueryValidator : AbstractValidator<GetWorkspaceUsersQuery>
{
    public GetWorkspaceUsersQueryValidator()
    {
        RuleFor(x => x.WorkspaceId)
            .NotEmpty();

        RuleFor(x => x.UserName)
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
    public required string RoleName { get; init; }
    public DateTime JoinedUtc { get; init; }
}

public sealed class GetWorkspaceUsersQueryHandler(ApplicationDbContext dbContext, UserManager<ApplicationUser> userManager) : FastEndpoints.CommandHandler<GetWorkspaceUsersQuery, GetWorkspaceUsersResult>, IQueryHandler<GetWorkspaceUsersQuery, GetWorkspaceUsersResult>
{
    public override async Task<GetWorkspaceUsersResult> ExecuteAsync(GetWorkspaceUsersQuery query, CancellationToken ct = default)
    {
        var user = await userManager.FindByNameAsync(query.UserName);

        if (user == null)
        {
            ThrowError("User does not exist", statusCode: 500);
        }

        // Check if user has access to this workspace
        var userWorkspace = await dbContext.WorkspaceUsers
            .FirstOrDefaultAsync(wu => wu.WorkspaceId == query.WorkspaceId && wu.UserId == user.Id, ct);

        if (userWorkspace == null)
        {
            ThrowError("You do not have access to this workspace", statusCode: 403);
        }

        var workspaceUsers = await dbContext.WorkspaceUsers
            .Where(wu => wu.WorkspaceId == query.WorkspaceId)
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
            .OrderBy(u => u.RoleName)
            .ThenBy(u => u.DisplayName)
            .ToListAsync(ct);

        return new GetWorkspaceUsersResult
        {
            Users = workspaceUsers
        };
    }
}
