using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Security;

namespace Skycamp.ApiService.Features.ProjectManagement.RemoveWorkspaceUser;

public sealed class RemoveWorkspaceUserEndpoint : MessageEndpointWithoutResponse<RemoveWorkspaceUserRequest, RemoveWorkspaceUserCommand>
{
    public override void Configure()
    {
        Delete("/projectmanagement/workspaces/{WorkspaceId}/users/{UserId}");
        Version(1);

        Description(b =>
        {
            b.WithName("RemoveWorkspaceUserV1");
        });

        Summary(s =>
        {
            s.Summary = "Removes a user from a workspace.";
            s.Description = "Removes a user from a workspace and all associated projects. Requires Owner or Admin role. Admins cannot remove Owners.";
        });
    }

    public override RemoveWorkspaceUserCommand MapToMessage(RemoveWorkspaceUserRequest r)
    {
        return new RemoveWorkspaceUserCommand()
        {
            CurrentUserName = User.GetRequiredUserName(),
            WorkspaceId = r.WorkspaceId,
            UserId = r.UserId
        };
    }
}

public sealed record RemoveWorkspaceUserRequest
{
    public Guid WorkspaceId { get; init; }
    public string UserId { get; init; } = null!;
}
