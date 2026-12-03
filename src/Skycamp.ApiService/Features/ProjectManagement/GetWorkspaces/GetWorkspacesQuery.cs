using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Paging;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Features.ProjectManagement.GetWorkspaces;

public sealed record GetWorkspacesQuery : IQuery<GetWorkspacesResult>
{
    public int Limit { get; init; } = 100;
    public string? Cursor { get; init; }
}

public sealed class GetWorkspacesQueryValidator : AbstractValidator<GetWorkspacesQuery>
{
    public GetWorkspacesQueryValidator()
    {
        RuleFor(x => x.Limit)
            .InclusiveBetween(1, 100);
    }
}

public sealed record GetWorkspacesResult
{
    public required List<GetWorkspacesResultItem> Workspaces { get; init; }
    public string? NextCursor { get; init; }
}

public sealed record GetWorkspacesResultItem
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

public sealed record GetWorkspacesPosition(string Name, Guid Id);

public sealed class GetWorkspacesQueryHandler(ApplicationDbContext dbContext, ICurrentUser currentUser, CursorProtector cursors)
    : IQueryHandler<GetWorkspacesQuery, GetWorkspacesResult>
{
    public async Task<GetWorkspacesResult> ExecuteAsync(GetWorkspacesQuery query, CancellationToken ct = default)
    {
        var user = await currentUser.GetAsync(ct);

        var scope = $"workspaces:{user.Id}";
        var position = cursors.Unprotect<GetWorkspacesPosition>(scope, query.Cursor);

        var workspaces = await new Keyset<WorkspaceUser>()
            .By(wu => wu.Workspace.Name, position?.Name ?? "")
            .By(wu => wu.WorkspaceId, position?.Id ?? default)
            .Apply(dbContext.WorkspaceUsers.Where(wu => wu.UserId == user.Id), isDescending: false, isFirstPage: position is null)
            .Take(query.Limit + 1)
            .Select(wu => new GetWorkspacesResultItem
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

        var page = workspaces.Take(query.Limit).ToList();

        return new GetWorkspacesResult
        {
            Workspaces = page,
            NextCursor = workspaces.Count > page.Count ? cursors.Protect(scope, new GetWorkspacesPosition(page[^1].Name, page[^1].Id)) : null
        };
    }
}
