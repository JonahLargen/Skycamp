using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Security;

namespace Skycamp.ApiService.Features.ProjectManagement.UpdateProjectProgress;

public sealed class UpdateProjectProgressEndpoint : MessageEndpointWithoutResponse<UpdateProjectProgressRequest, UpdateProjectProgressCommand>
{
    public override void Configure()
    {
        Post("/projectmanagement/workspaces/{WorkspaceId}/projects/{ProjectId}/updateprogress");
        Version(1);

        Description(b =>
        {
            b.WithName("UpdateProjectProgressV1");
        });

        Summary(s =>
        {
            s.Summary = "Updates the progres of a project.";
            s.Description = "Updates the progress of a project in a specific workspace.";
        });
    }

    public override UpdateProjectProgressCommand MapToMessage(UpdateProjectProgressRequest r)
    {
        return new UpdateProjectProgressCommand
        {
            ProjectId = r.ProjectId,
            WorkspaceId = r.WorkspaceId,
            UpdateUserName = User.GetRequiredUserName(),
            Progress = r.Progress
        };
    }
}

public sealed class UpdateProjectProgressRequest
{
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public decimal Progress { get; set; }
}
