using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Security;

namespace Skycamp.ApiService.Features.ProjectManagement.UpdateProject;

public sealed class UpdateProjectEndpoint : MessageEndpointWithoutResponse<UpdateProjectRequest, UpdateProjectCommand>
{
    public override void Configure()
    {
        Put("/projectmanagement/workspaces/{WorkspaceId}/projects/{ProjectId}");
        Version(1);

        Description(b =>
        {
            b.WithName("UpdateProjectV1");
        });

        Summary(s =>
        {
            s.Summary = "Update an existing project";
            s.Description = "Updates an existing project in the system.";
        });
    }

    public override UpdateProjectCommand MapToMessage(UpdateProjectRequest r)
    {
        return new UpdateProjectCommand
        {
            ProjectId = r.ProjectId,
            WorkspaceId = r.WorkspaceId,
            Name = r.Name,
            Description = r.Description,
            UpdateUserName = User.GetRequiredUserName(),
            IsAllAccess = r.IsAllAccess
        };
    }
}

public sealed class UpdateProjectRequest
{
    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public bool IsAllAccess { get; set; }
}
