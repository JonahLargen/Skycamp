using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;

namespace Skycamp.ApiService.Features.ProjectManagement.GetProjectActivities;

public sealed record GetProjectActivitiesQuery : IQuery<GetProjectActivitiesResult>
{
    public required Guid ProjectId { get; set; }
    public int Limit { get; set; } = 25;
}

public sealed class GetProjectActivitiesQueryValidator : AbstractValidator<GetProjectActivitiesQuery>
{
    public GetProjectActivitiesQueryValidator()
    {
        RuleFor(x => x.ProjectId)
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

public sealed class GetProjectActivitiesQueryHandler(ApplicationDbContext dbContext, AccessGuard access) : IQueryHandler<GetProjectActivitiesQuery, GetProjectActivitiesResult>
{
    public async Task<GetProjectActivitiesResult> ExecuteAsync(GetProjectActivitiesQuery query, CancellationToken ct = default)
    {
        await access.RequireProjectAsync(query.ProjectId, Permission.ViewProject, ct);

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
