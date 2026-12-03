using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Security;

namespace Skycamp.ApiService.Features.ProjectManagement.UpdateWorkspaceUser;

public sealed class UpdateWorkspaceUserEndpoint : MessageEndpointWithoutResponse<UpdateWorkspaceUserRequest, UpdateWorkspaceUserCommand>
{
    public override void Configure()
    {
        Put("/projectmanagement/workspaces/{WorkspaceId}/users/{UserId}");
        Version(1);

        Description(b =>
        {
            b.WithName("UpdateWorkspaceUserV1");
        });

        Summary(s =>
        {
            s.Summary = "Updates a user's role in a workspace.";
            s.Description = "Updates a workspace user's role. Requires Owner or Admin role. Admins cannot modify Owners.";
        });
    }

    public override UpdateWorkspaceUserCommand MapToMessage(UpdateWorkspaceUserRequest r)
    {
        return new UpdateWorkspaceUserCommand()
        {
            CurrentUserName = User.GetRequiredUserName(),
            WorkspaceId = r.WorkspaceId,
            UserId = r.UserId,
            RoleName = r.RoleName
        };
    }
}

public sealed record UpdateWorkspaceUserRequest
{
    public Guid WorkspaceId { get; init; }
    public string UserId { get; init; } = null!;
    public required string RoleName { get; init; }
}
