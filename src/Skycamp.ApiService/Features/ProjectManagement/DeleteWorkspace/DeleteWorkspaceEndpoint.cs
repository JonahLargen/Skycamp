using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Security;

namespace Skycamp.ApiService.Features.ProjectManagement.DeleteWorkspace;

public sealed class DeleteWorkspaceEndpoint : MessageEndpointWithoutResponse<DeleteWorkspaceRequest, DeleteWorkspaceCommand>
{
    public override void Configure()
    {
        Delete("/projectmanagement/workspaces/{Id}");
        Version(1);

        Description(b =>
        {
            b.WithName("DeleteWorkspaceV1");
        });

        Summary(s =>
        {
            s.Summary = "Delete an existing workspace";
            s.Description = "Deletes an existing workspace in the system.";
        });
    }

    public override DeleteWorkspaceCommand MapToMessage(DeleteWorkspaceRequest r)
    {
        return new DeleteWorkspaceCommand
        {
            Id = r.Id,
            DeleteUserName = User.GetRequiredUserName()
        };
    }
}

public sealed record DeleteWorkspaceRequest
{
    public Guid Id { get; set; }
}
