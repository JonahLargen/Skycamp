using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Paging;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Features.ProjectManagement.GetAllAccessProjects;

public sealed record GetAllAccessProjectsQuery : IQuery<GetAllAccessProjectsResult>
{
    public required Guid WorkspaceId { get; init; }
    public int Limit { get; init; } = 100;
    public string? Cursor { get; init; }
}

public sealed class GetAllAccessProjectsQueryValidator : AbstractValidator<GetAllAccessProjectsQuery>
{
    public GetAllAccessProjectsQueryValidator()
    {
        RuleFor(x => x.WorkspaceId)
            .NotEmpty();

        RuleFor(x => x.Limit)
            .InclusiveBetween(1, 100);
    }
}

public sealed record GetAllAccessProjectsResult
{
    public List<GetAllAccessProjectsResultProject> Projects { get; init; } = [];
    public string? NextCursor { get; init; }
}

public sealed record GetAllAccessProjectsResultProject
{
    public required Guid Id { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public decimal Progress { get; init; }
    public DateTime CreatedUtc { get; init; }
    public DateTime? ArchivedUtc { get; init; }
}

public sealed record GetAllAccessProjectsPosition(string Name, Guid Id);

public sealed class GetAllAccessProjectsQueryHandler(ApplicationDbContext dbContext, AccessGuard access, CursorProtector cursors)
    : IQueryHandler<GetAllAccessProjectsQuery, GetAllAccessProjectsResult>
{
    public async Task<GetAllAccessProjectsResult> ExecuteAsync(GetAllAccessProjectsQuery query, CancellationToken ct = default)
    {
        var (workspace, _, user) = await access.RequireWorkspaceAsync(query.WorkspaceId, Permission.ViewWorkspace, ct);

        var scope = $"all-access-projects:{user.Id}:{workspace.Id}";
        var position = cursors.Unprotect<GetAllAccessProjectsPosition>(scope, query.Cursor);

        var joinable = dbContext.Projects
            .Where(p => p.WorkspaceId == workspace.Id && p.IsAllAccess && !p.Users.Any(pu => pu.UserId == user.Id));

        var projects = await new Keyset<Project>()
            .By(p => p.Name, position?.Name ?? "")
            .By(p => p.Id, position?.Id ?? default)
            .Apply(joinable, isDescending: false, isFirstPage: position is null)
            .Take(query.Limit + 1)
            .Select(p => new GetAllAccessProjectsResultProject
            {
                Id = p.Id,
                Name = p.Name,
                Description = p.Description,
                Progress = p.Progress,
                CreatedUtc = p.CreatedUtc,
                ArchivedUtc = p.ArchivedUtc
            })
            .ToListAsync(ct);

        var page = projects.Take(query.Limit).ToList();

        return new GetAllAccessProjectsResult
        {
            Projects = page,
            NextCursor = projects.Count > page.Count ? cursors.Protect(scope, new GetAllAccessProjectsPosition(page[^1].Name, page[^1].Id)) : null
        };
    }
}
