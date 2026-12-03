using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Paging;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Features.ProjectManagement.GetProjectActivities;

public sealed record GetProjectActivitiesQuery : IQuery<GetProjectActivitiesResult>
{
    public required Guid ProjectId { get; set; }
    public int Limit { get; set; } = 25;
    public string? Cursor { get; init; }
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
    public string? NextCursor { get; init; }
}

public sealed record GetProjectActivitiesResultActivity
{
    public required Guid Id { get; init; }
    public required string UserName { get; set; }
    public string? UserAvatar { get; set; }
    public required string Description { get; set; }
    public required string ActivityType { get; set; }
    public DateTime Timestamp { get; set; }
}

public sealed record GetProjectActivitiesPosition(DateTime OccurredUtc, Guid Id);

public sealed class GetProjectActivitiesQueryHandler(ApplicationDbContext dbContext, AccessGuard access, CursorProtector cursors) : IQueryHandler<GetProjectActivitiesQuery, GetProjectActivitiesResult>
{
    public async Task<GetProjectActivitiesResult> ExecuteAsync(GetProjectActivitiesQuery query, CancellationToken ct = default)
    {
        await access.RequireProjectAsync(query.ProjectId, Permission.ViewProject, ct);

        var scope = $"activities:{query.ProjectId:N}";
        var position = cursors.Unprotect<GetProjectActivitiesPosition>(scope, query.Cursor);

        var activities = await new Keyset<ProjectActivity>()
            .By(pa => pa.OccurredUtc, position?.OccurredUtc ?? default)
            .By(pa => pa.Id, position?.Id ?? default)
            .Apply(dbContext.ProjectActivities.Where(pa => pa.ProjectId == query.ProjectId), isDescending: true, isFirstPage: position is null)
            .Take(query.Limit + 1)
            .Select(pa => new GetProjectActivitiesResultActivity
            {
                Id = pa.Id,
                UserName = pa.UserDisplayName ?? "Unknown User",
                UserAvatar = pa.UserAvatarUrl,
                Description = pa.Message,
                ActivityType = pa.ActivityType,
                Timestamp = pa.OccurredUtc
            })
            .ToListAsync(ct);

        var page = activities.Take(query.Limit).ToList();

        return new GetProjectActivitiesResult
        {
            Activities = page,
            NextCursor = activities.Count > page.Count
                ? cursors.Protect(scope, new GetProjectActivitiesPosition(page[^1].Timestamp, page[^1].Id))
                : null
        };
    }
}
