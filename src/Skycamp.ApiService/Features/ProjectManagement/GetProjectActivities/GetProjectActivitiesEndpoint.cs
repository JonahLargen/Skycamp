using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Security;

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
            s.Description = "Retrieves recent activities for a specific project.";
        });
    }

    public override GetProjectActivitiesResponse MapFromResult(GetProjectActivitiesResult e)
    {
        return new GetProjectActivitiesResponse
        {
            Activities = e.Activities.Select(a => new GetProjectActivitiesResponseActivity
            {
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
            UserName = User.GetRequiredUserName(),
            Limit = r.Limit ?? 20
        };
    }
}

public sealed record GetProjectActivitiesRequest
{
    public Guid ProjectId { get; init; }
    public int? Limit { get; init; }
}

public sealed record GetProjectActivitiesResponse
{
    public List<GetProjectActivitiesResponseActivity> Activities { get; set; } = [];
}

public sealed record GetProjectActivitiesResponseActivity
{
    public required string UserName { get; set; }
    public string? UserAvatar { get; set; }
    public required string Description { get; set; }
    public required string ActivityType { get; init; }
    public DateTime Timestamp { get; set; }
}
