using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;

namespace Skycamp.ApiService.Features.ProjectManagement.GetAllAccessProjects;

public sealed record GetAllAccessProjectsQuery : IQuery<GetAllAccessProjectsResult>
{
    public required Guid WorkspaceId { get; init; }
}

public sealed class GetAllAccessProjectsQueryValidator : AbstractValidator<GetAllAccessProjectsQuery>
{
    public GetAllAccessProjectsQueryValidator()
    {
        RuleFor(x => x.WorkspaceId)
            .NotEmpty();
    }
}

public sealed record GetAllAccessProjectsResult
{
    public List<GetAllAccessProjectsResultProject> Projects { get; init; } = [];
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

public sealed class GetAllAccessProjectsQueryHandler(ApplicationDbContext dbContext, AccessGuard access) : IQueryHandler<GetAllAccessProjectsQuery, GetAllAccessProjectsResult>
{
    public async Task<GetAllAccessProjectsResult> ExecuteAsync(GetAllAccessProjectsQuery query, CancellationToken ct = default)
    {
        var (workspace, _, user) = await access.RequireWorkspaceAsync(query.WorkspaceId, Permission.ViewWorkspace, ct);

        var projects = await dbContext.Projects
            .Where(p => p.WorkspaceId == workspace.Id && p.IsAllAccess && !p.Users.Any(pu => pu.UserId == user.Id))
            .OrderBy(p => p.Name)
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

        return new GetAllAccessProjectsResult
        {
            Projects = projects
        };
    }
}
