using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;

namespace Skycamp.ApiService.Features.ProjectManagement.GetAllAccessProjects;

public sealed record GetAllAccessProjectsQuery : IQuery<GetAllAccessProjectsResult>
{
    public required Guid WorkspaceId { get; init; }
    public required string UserName { get; init; }
}

public sealed class GetAllAccessProjectsQueryValidator : AbstractValidator<GetAllAccessProjectsQuery>
{
    public GetAllAccessProjectsQueryValidator()
    {
        RuleFor(x => x.WorkspaceId)
            .NotEmpty();

        RuleFor(x => x.UserName)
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

public sealed class GetAllAccessProjectsQueryHandler(ApplicationDbContext dbContext, UserManager<ApplicationUser> userManager) : FastEndpoints.CommandHandler<GetAllAccessProjectsQuery, GetAllAccessProjectsResult>, IQueryHandler<GetAllAccessProjectsQuery, GetAllAccessProjectsResult>
{
    public override async Task<GetAllAccessProjectsResult> ExecuteAsync(GetAllAccessProjectsQuery query, CancellationToken ct = default)
    {
        var user = await userManager.FindByNameAsync(query.UserName);

        if (user == null)
        {
            ThrowError("User does not exist", statusCode: 500);
        }

        // Check if user is in the workspace
        var workspaceUser = await dbContext.WorkspaceUsers
            .FirstOrDefaultAsync(wu => wu.WorkspaceId == query.WorkspaceId && wu.UserId == user.Id, ct);

        if (workspaceUser == null)
        {
            ThrowError("You do not have access to this workspace", statusCode: 403);
        }

        // Get all all-access projects in this workspace that the user is NOT already a member of
        var allAccessProjects = await dbContext.Projects
            .Where(p => p.WorkspaceId == query.WorkspaceId && p.IsAllAccess && !p.Users.Any(pu => pu.UserId == user.Id))
            .Select(p => new GetAllAccessProjectsResultProject
            {
                Id = p.Id,
                Name = p.Name,
                Description = p.Description,
                Progress = p.Progress,
                CreatedUtc = p.CreatedUtc,
                ArchivedUtc = p.ArchivedUtc
            })
            .OrderBy(p => p.Name)
            .ToListAsync(ct);

        return new GetAllAccessProjectsResult
        {
            Projects = allAccessProjects
        };
    }
}
