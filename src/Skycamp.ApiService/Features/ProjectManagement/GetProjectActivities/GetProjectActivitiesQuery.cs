using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;

namespace Skycamp.ApiService.Features.ProjectManagement.GetProjectActivities;

public sealed record GetProjectActivitiesQuery : IQuery<GetProjectActivitiesResult>
{
    public required Guid ProjectId { get; set; }
    public required string UserName { get; set; }
    public int Limit { get; set; } = 25;
}

public sealed class GetProjectActivitiesQueryValidator : AbstractValidator<GetProjectActivitiesQuery>
{
    public GetProjectActivitiesQueryValidator()
    {
        RuleFor(x => x.ProjectId)
            .NotEmpty();

        RuleFor(x => x.UserName)
            .NotEmpty();

        RuleFor(x => x.Limit)
            .GreaterThan(0)
            .LessThanOrEqualTo(100);
    }
}

public sealed record GetProjectActivitiesResult
{
    public List<GetProjectActivitiesResultActivity> Activities { get; set; } = [];
}

public sealed record GetProjectActivitiesResultActivity
{
    public required string UserName { get; set; }
    public string? UserAvatar { get; set; }
    public required string Description { get; set; }
    public required string ActivityType { get; set; }
    public DateTime Timestamp { get; set; }
}

public sealed class GetProjectActivitiesQueryHandler(ApplicationDbContext dbContext, UserManager<ApplicationUser> userManager) : FastEndpoints.CommandHandler<GetProjectActivitiesQuery, GetProjectActivitiesResult>, IQueryHandler<GetProjectActivitiesQuery, GetProjectActivitiesResult>
{
    public override async Task<GetProjectActivitiesResult> ExecuteAsync(GetProjectActivitiesQuery query, CancellationToken ct = default)
    {
        var user = await userManager.FindByNameAsync(query.UserName);

        if (user == null)
        {
            ThrowError("User does not exist", statusCode: 500);
        }

        var project = await dbContext.Projects
            .FirstOrDefaultAsync(p => p.Id == query.ProjectId, ct);

        if (project == null)
        {
            ThrowError("Project does not exist", statusCode: 404);
        }

        var projectUser = await dbContext.ProjectUsers
            .FirstOrDefaultAsync(pu => pu.ProjectId == project.Id && pu.UserId == user.Id, ct);

        if (projectUser == null)
        {
            ThrowError("You do not have access to this project", statusCode: 403);
        }

        // Get recent activities from ProjectActivity table
        var activities = await dbContext.ProjectActivities
            .Where(pa => pa.ProjectId == query.ProjectId)
            .OrderByDescending(pa => pa.OccurredUtc)
            .Take(query.Limit)
            .Select(pa => new GetProjectActivitiesResultActivity
            {
                UserName = pa.UserDisplayName ?? "Unknown User",
                UserAvatar = pa.UserAvatarUrl,
                Description = pa.Message,
                ActivityType = pa.ActivityType,
                Timestamp = pa.OccurredUtc
            })
            .ToListAsync(ct);

        return new GetProjectActivitiesResult
        {
            Activities = activities
        };
    }
}
