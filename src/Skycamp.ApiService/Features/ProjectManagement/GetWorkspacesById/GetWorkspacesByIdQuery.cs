using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Features.ProjectManagement.GetWorkspacesById;

public sealed record GetWorkspacesByIdQuery : IQuery<GetWorkspacesByIdResult>;

public sealed record GetWorkspacesByIdResult
{
    public required List<GetWorkspacesByIdResultItem> Workspaces { get; init; }
}

public sealed record GetWorkspacesByIdResultItem
{
    public required Guid Id { get; init; }
    public required byte[] RowVersion { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public required Role RoleName { get; init; }
    public string? CreateUserId { get; init; }
    public string? CreateUserDisplayName { get; init; }
    public DateTime CreatedUtc { get; init; }
    public DateTime LastUpdatedUtc { get; init; }
    public int MemberCount { get; init; }
}

public sealed class GetWorkspacesByIdQueryHandler(ApplicationDbContext dbContext, ICurrentUser currentUser) : IQueryHandler<GetWorkspacesByIdQuery, GetWorkspacesByIdResult>
{
    public async Task<GetWorkspacesByIdResult> ExecuteAsync(GetWorkspacesByIdQuery query, CancellationToken ct = default)
    {
        var user = await currentUser.GetAsync(ct);

        var workspaces = await dbContext.WorkspaceUsers
            .Where(wu => wu.UserId == user.Id)
            .OrderBy(wu => wu.Workspace.Name)
            .Select(wu => new GetWorkspacesByIdResultItem
            {
                Id = wu.Workspace.Id,
                RowVersion = wu.Workspace.RowVersion,
                Name = wu.Workspace.Name,
                Description = wu.Workspace.Description,
                RoleName = wu.RoleName,
                CreateUserId = wu.Workspace.CreateUserId,
                CreateUserDisplayName = wu.Workspace.CreateUser.DisplayName,
                CreatedUtc = wu.Workspace.CreatedUtc,
                LastUpdatedUtc = wu.Workspace.LastUpdatedUtc,
                MemberCount = dbContext.WorkspaceUsers.Count(u => u.WorkspaceId == wu.WorkspaceId)
            })
            .ToListAsync(ct);

        return new GetWorkspacesByIdResult
        {
            Workspaces = workspaces
        };
    }
}
