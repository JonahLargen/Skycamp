using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Security;

namespace Skycamp.ApiService.Features.ProjectManagement.AddProjectUser;

public sealed class AddProjectUserEndpoint : MessageEndpointWithoutResponse<AddProjectUserRequest, AddProjectUserCommand>
{
    public override void Configure()
    {
        Post("/projectmanagement/workspaces/{WorkspaceId}/projects/{ProjectId}/users");
        Version(1);

        Description(b =>
        {
            b.WithName("AddProjectUserV1");
        });

        Summary(s =>
        {
            s.Summary = "Adds a user to a project.";
            s.Description = "Adds a workspace user to a project with the specified role. Requires Owner or Admin role on the project.";
        });
    }

    public override AddProjectUserCommand MapToMessage(AddProjectUserRequest r)
    {
        return new AddProjectUserCommand()
        {
            CurrentUserName = User.GetRequiredUserName(),
            WorkspaceId = r.WorkspaceId,
            ProjectId = r.ProjectId,
            UserId = r.UserId,
            RoleName = r.RoleName
        };
    }
}

public sealed record AddProjectUserRequest
{
    public Guid WorkspaceId { get; init; }
    public Guid ProjectId { get; init; }
    public required string UserId { get; init; }
    public required string RoleName { get; init; }
}
