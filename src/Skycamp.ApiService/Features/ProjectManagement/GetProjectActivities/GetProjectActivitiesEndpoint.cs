using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;

namespace Skycamp.ApiService.Features.ProjectManagement.GetProjectActivities;

public sealed class GetProjectActivitiesEndpoint : MessageEndpoint<GetProjectActivitiesRequest, GetProjectActivitiesResponse, GetProjectActivitiesQuery, GetProjectActivitiesResult>
{
    public override void Configure()
    {
        Get("/projectmanagement/projects/{ProjectId}/activities");
        Version(1);

        Description(b =>
        {
            b.WithName("GetProjectActivitiesV1");
        });

        Summary(s =>
        {
            s.Summary = "Get project activities";
            s.Description = "Retrieves the activities of a project, latest first, one page at a time.";
        });
    }

    public override GetProjectActivitiesResponse MapFromResult(GetProjectActivitiesResult e)
    {
        return new GetProjectActivitiesResponse
        {
            NextCursor = e.NextCursor,
            Activities = e.Activities.Select(a => new GetProjectActivitiesResponseActivity
            {
                Id = a.Id,
                UserName = a.UserName,
                UserAvatar = a.UserAvatar,
                Description = a.Description,
                ActivityType = a.ActivityType,
                Timestamp = a.Timestamp
            }).ToList()
        };
    }

    public override GetProjectActivitiesQuery MapToMessage(GetProjectActivitiesRequest r)
    {
        return new GetProjectActivitiesQuery
        {
            ProjectId = r.ProjectId,
            Limit = r.Limit ?? 20,
            Cursor = r.Cursor
        };
    }
}

public sealed record GetProjectActivitiesRequest
{
    public Guid ProjectId { get; init; }
    public int? Limit { get; init; }
    public string? Cursor { get; init; }
}

public sealed record GetProjectActivitiesResponse
{
    public List<GetProjectActivitiesResponseActivity> Activities { get; set; } = [];
    public string? NextCursor { get; init; }
}

public sealed record GetProjectActivitiesResponseActivity
{
    public required Guid Id { get; init; }
    public required string UserName { get; set; }
    public string? UserAvatar { get; set; }
    public required string Description { get; set; }
    public required string ActivityType { get; init; }
    public DateTime Timestamp { get; set; }
}
