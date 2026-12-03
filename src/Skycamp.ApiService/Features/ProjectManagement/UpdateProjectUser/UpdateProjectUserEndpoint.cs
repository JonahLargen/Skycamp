using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Security;

namespace Skycamp.ApiService.Features.ProjectManagement.UpdateProjectUser;

public sealed class UpdateProjectUserEndpoint : MessageEndpointWithoutResponse<UpdateProjectUserRequest, UpdateProjectUserCommand>
{
    public override void Configure()
    {
        Put("/projectmanagement/workspaces/{WorkspaceId}/projects/{ProjectId}/users/{UserId}");
        Version(1);

        Description(b =>
        {
            b.WithName("UpdateProjectUserV1");
        });

        Summary(s =>
        {
            s.Summary = "Updates a user's role in a project.";
            s.Description = "Updates a project user's role. Requires Owner or Admin role. Admins cannot modify Owners.";
        });
    }

    public override UpdateProjectUserCommand MapToMessage(UpdateProjectUserRequest r)
    {
        return new UpdateProjectUserCommand()
        {
            CurrentUserName = User.GetRequiredUserName(),
            WorkspaceId = r.WorkspaceId,
            ProjectId = r.ProjectId,
            UserId = r.UserId,
            RoleName = r.RoleName
        };
    }
}

public sealed record UpdateProjectUserRequest
{
    public Guid WorkspaceId { get; init; }
    public Guid ProjectId { get; init; }
    public string UserId { get; init; } = null!;
    public required string RoleName { get; init; }
}
