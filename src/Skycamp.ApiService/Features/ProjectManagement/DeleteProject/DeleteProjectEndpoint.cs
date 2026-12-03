using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Security;

namespace Skycamp.ApiService.Features.ProjectManagement.DeleteProject;

public sealed class DeleteProjectEndpoint : MessageEndpointWithoutResponse<DeleteProjectRequest, DeleteProjectCommand>
{
    public override void Configure()
    {
        Delete("/projectmanagement/workspaces/{WorkspaceId}/projects/{ProjectId}");
        Version(1);

        Description(b =>
        {
            b.WithName("DeleteProjectV1");
        });

        Summary(s =>
        {
            s.Summary = "Delete an existing project";
            s.Description = "Deletes an existing project in the system.";
        });
    }

    public override DeleteProjectCommand MapToMessage(DeleteProjectRequest r)
    {
        return new DeleteProjectCommand
        {
            ProjectId = r.ProjectId,
            WorkspaceId = r.WorkspaceId,
            DeleteUserName = User.GetRequiredUserName()
        };
    }
}

public sealed class DeleteProjectRequest
{
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
}
