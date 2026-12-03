using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Security;

namespace Skycamp.ApiService.Features.ProjectManagement.DeleteProjectDates;

public sealed class DeleteProjectDatesEndpoint : MessageEndpointWithoutResponse<DeleteProjectDatesRequest, DeleteProjectDatesCommand>
{
    public override void Configure()
    {
        Post("/projectmanagement/workspaces/{WorkspaceId}/projects/{ProjectId}/deletedates");
        Version(1);

        Description(b =>
        {
            b.WithName("DeleteProjectDatesV1");
        });

        Summary(s =>
        {
            s.Summary = "Deletes the dates of a project.";
            s.Description = "Deletes the dates of a project in a specific workspace.";
        });
    }

    public override DeleteProjectDatesCommand MapToMessage(DeleteProjectDatesRequest r)
    {
        return new DeleteProjectDatesCommand
        {
            ProjectId = r.ProjectId,
            WorkspaceId = r.WorkspaceId,
            DeleteUserName = User.GetRequiredUserName()
        };
    }
}

public sealed class DeleteProjectDatesRequest
{
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
}
