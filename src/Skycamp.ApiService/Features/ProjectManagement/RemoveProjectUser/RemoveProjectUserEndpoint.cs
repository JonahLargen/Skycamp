using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Security;

namespace Skycamp.ApiService.Features.ProjectManagement.RemoveProjectUser;

public sealed class RemoveProjectUserEndpoint : MessageEndpointWithoutResponse<RemoveProjectUserRequest, RemoveProjectUserCommand>
{
    public override void Configure()
    {
        Delete("/projectmanagement/workspaces/{WorkspaceId}/projects/{ProjectId}/users/{UserId}");
        Version(1);

        Description(b =>
        {
            b.WithName("RemoveProjectUserV1");
        });

        Summary(s =>
        {
            s.Summary = "Removes a user from a project.";
            s.Description = "Removes a user from a project. Requires Owner or Admin role. Admins cannot remove Owners.";
        });
    }

    public override RemoveProjectUserCommand MapToMessage(RemoveProjectUserRequest r)
    {
        return new RemoveProjectUserCommand()
        {
            CurrentUserName = User.GetRequiredUserName(),
            WorkspaceId = r.WorkspaceId,
            ProjectId = r.ProjectId,
            UserId = r.UserId
        };
    }
}

public sealed record RemoveProjectUserRequest
{
    public Guid WorkspaceId { get; init; }
    public Guid ProjectId { get; init; }
    public string UserId { get; init; } = null!;
}
