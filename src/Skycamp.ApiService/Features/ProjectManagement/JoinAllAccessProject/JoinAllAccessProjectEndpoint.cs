using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Security;

namespace Skycamp.ApiService.Features.ProjectManagement.JoinAllAccessProject;

public sealed class JoinAllAccessProjectEndpoint : MessageEndpointWithoutResponse<EmptyRequest, JoinAllAccessProjectCommand>
{
    public override void Configure()
    {
        Post("/projectmanagement/workspaces/{WorkspaceId}/projects/{ProjectId}/join");
        Version(1);

        Description(b =>
        {
            b.WithName("JoinAllAccessProjectV1");
        });

        Summary(s =>
        {
            s.Summary = "Joins an all-access project.";
            s.Description = "Adds the current user to an all-access project as a Viewer. User must be a workspace member.";
        });
    }

    public override JoinAllAccessProjectCommand MapToMessage(EmptyRequest request)
    {
        return new JoinAllAccessProjectCommand()
        {
            UserName = User.GetRequiredUserName(),
            WorkspaceId = Route<Guid>("WorkspaceId"),
            ProjectId = Route<Guid>("ProjectId")
        };
    }
}
