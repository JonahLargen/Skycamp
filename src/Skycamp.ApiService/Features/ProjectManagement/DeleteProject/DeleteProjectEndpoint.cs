using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Http;

namespace Skycamp.ApiService.Features.ProjectManagement.DeleteProject;

public sealed class DeleteProjectEndpoint : MessageEndpointWithoutResponse<DeleteProjectRequest, DeleteProjectCommand>
{
    public override void Configure()
    {
        Delete("/projectmanagement/workspaces/{WorkspaceId}/projects/{ProjectId}");
        Version(1);

        Description(b =>
        {
            b.WithName("DeleteProjectV1")
                .ProducesProblemDetails(StatusCodes.Status412PreconditionFailed, Problems.ContentType)
                .ProducesProblemDetails(StatusCodes.Status428PreconditionRequired, Problems.ContentType);
        });

        Summary(s =>
        {
            s.Summary = "Delete an existing project";
            s.Description = "Deletes an existing project in the system.";
        });
    }

    public override DeleteProjectCommand MapToMessage(DeleteProjectRequest r)
    {
        return new DeleteProjectCommand
        {
            ExpectedVersion = VersionPrecondition.FromIfMatch(r.IfMatch),
            ProjectId = r.ProjectId,
            WorkspaceId = r.WorkspaceId
        };
    }
}

public sealed class DeleteProjectRequest
{
    [FromHeader("If-Match", IsRequired = false)]
    public string? IfMatch { get; init; }

    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
}
