using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Security;

namespace Skycamp.ApiService.Features.ProjectManagement.AddWorkspaceUser;

public sealed class AddWorkspaceUserEndpoint : MessageEndpointWithoutResponse<AddWorkspaceUserRequest, AddWorkspaceUserCommand>
{
    public override void Configure()
    {
        Post("/projectmanagement/workspaces/{WorkspaceId}/users");
        Version(1);

        Description(b =>
        {
            b.WithName("AddWorkspaceUserV1");
        });

        Summary(s =>
        {
            s.Summary = "Adds a user to a workspace.";
            s.Description = "Adds a user to a workspace with the specified role. Requires Owner or Admin role.";
        });
    }

    public override AddWorkspaceUserCommand MapToMessage(AddWorkspaceUserRequest r)
    {
        return new AddWorkspaceUserCommand()
        {
            CurrentUserName = User.GetRequiredUserName(),
            WorkspaceId = r.WorkspaceId,
            UserId = r.UserId,
            RoleName = r.RoleName
        };
    }
}

public sealed record AddWorkspaceUserRequest
{
    public Guid WorkspaceId { get; init; }
    public required string UserId { get; init; }
    public required string RoleName { get; init; }
}
