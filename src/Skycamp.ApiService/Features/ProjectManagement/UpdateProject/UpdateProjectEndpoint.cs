using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Http;

namespace Skycamp.ApiService.Features.ProjectManagement.UpdateProject;

public sealed class UpdateProjectEndpoint : MessageEndpointWithoutResponse<UpdateProjectRequest, UpdateProjectCommand>
{
    public override void Configure()
    {
        Put("/projectmanagement/workspaces/{WorkspaceId}/projects/{ProjectId}");
        Version(1);

        Description(b =>
        {
            b.WithName("UpdateProjectV1")
                .ProducesProblemDetails(StatusCodes.Status412PreconditionFailed, Problems.ContentType)
                .ProducesProblemDetails(StatusCodes.Status428PreconditionRequired, Problems.ContentType);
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
            ExpectedVersion = VersionPrecondition.FromIfMatch(r.IfMatch),
            ProjectId = r.ProjectId,
            WorkspaceId = r.WorkspaceId,
            Name = r.Name,
            Description = r.Description,
            IsAllAccess = r.IsAllAccess
        };
    }
}

public sealed class UpdateProjectRequest
{
    [FromHeader("If-Match", IsRequired = false)]
    public string? IfMatch { get; init; }

    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public bool IsAllAccess { get; set; }
}
