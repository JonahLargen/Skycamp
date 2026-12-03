using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Security;

namespace Skycamp.ApiService.Features.ProjectManagement.UpdateProjectDates;

public sealed class UpdateProjectDatesEndpoint : MessageEndpointWithoutResponse<UpdateProjectDatesRequest, UpdateProjectDatesCommand>
{
    public override void Configure()
    {
        Post("/projectmanagement/workspaces/{WorkspaceId}/projects/{ProjectId}/updatedates");
        Version(1);

        Description(b =>
        {
            b.WithName("UpdateProjectDatesV1");
        });

        Summary(s =>
        {
            s.Summary = "Updates the dates of a project.";
            s.Description = "Updates the dates of a project in a specific workspace.";
        });
    }

    public override UpdateProjectDatesCommand MapToMessage(UpdateProjectDatesRequest r)
    {
        return new UpdateProjectDatesCommand
        {
            ProjectId = r.ProjectId,
            WorkspaceId = r.WorkspaceId,
            UpdateUserName = User.GetRequiredUserName(),
            StartDate = r.StartDate,
            EndDate = r.EndDate
        };
    }
}

public sealed class UpdateProjectDatesRequest
{
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
}
