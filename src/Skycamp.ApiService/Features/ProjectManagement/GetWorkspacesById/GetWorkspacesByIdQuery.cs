using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;

namespace Skycamp.ApiService.Features.ProjectManagement.GetWorkspacesById;

public sealed record GetWorkspacesByIdQuery : IQuery<GetWorkspacesByIdResult>
{
    public required string UserName { get; init; }
}

public sealed class GetWorkspacesByIdQueryValidator : AbstractValidator<GetWorkspacesByIdQuery>
{
    public GetWorkspacesByIdQueryValidator()
    {
        RuleFor(x => x.UserName)
            .NotEmpty();
    }
}

public sealed record GetWorkspacesByIdResult
{
    public required List<GetWorkspacesByIdResultItem> Workspaces { get; init; }
}

public sealed record GetWorkspacesByIdResultItem
{
    public required Guid Id { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public required string RoleName { get; init; }
    public string? CreateUserId { get; init; }
    public string? CreateUserDisplayName { get; init; }
    public DateTime CreatedUtc { get; init; }
    public DateTime LastUpdatedUtc { get; init; }
    public int MemberCount { get; init; }
}

public sealed class GetWorkspacesByIdQueryHandler(ApplicationDbContext dbContext, UserManager<ApplicationUser> userManager) : FastEndpoints.CommandHandler<GetWorkspacesByIdQuery, GetWorkspacesByIdResult>, IQueryHandler<GetWorkspacesByIdQuery, GetWorkspacesByIdResult>
{
    public override async Task<GetWorkspacesByIdResult> ExecuteAsync(GetWorkspacesByIdQuery query, CancellationToken ct = default)
    {
        var user = await userManager.FindByNameAsync(query.UserName);

        if (user == null)
        {
            ThrowError("User does not exist", statusCode: 500);
        }

        var workspaces = await dbContext.WorkspaceUsers
            .Include(w => w.Workspace)
            .ThenInclude(w => w.CreateUser)
            .Where(wu => wu.UserId == user.Id)
            .OrderBy(wu => wu.Workspace.Name)
            .Select(wu => new GetWorkspacesByIdResultItem
            {
                Id = wu.Workspace.Id,
                Name = wu.Workspace.Name,
                Description = wu.Workspace.Description,
                RoleName = wu.RoleName,
                CreateUserId = wu.Workspace.CreateUserId,
                CreateUserDisplayName = wu.Workspace.CreateUser.DisplayName,
                CreatedUtc = wu.Workspace.CreatedUtc,
                LastUpdatedUtc = wu.Workspace.LastUpdatedUtc,
                MemberCount = dbContext.WorkspaceUsers.Count(u => u.WorkspaceId == wu.WorkspaceId)
            })
            .ToListAsync(cancellationToken: ct);

        return new GetWorkspacesByIdResult
        {
            Workspaces = workspaces
        };
    }
}
