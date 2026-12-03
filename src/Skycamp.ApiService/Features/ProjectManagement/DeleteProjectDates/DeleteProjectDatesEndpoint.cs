using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Http;

namespace Skycamp.ApiService.Features.ProjectManagement.DeleteProjectDates;

public sealed class DeleteProjectDatesEndpoint : MessageEndpointWithoutResponse<DeleteProjectDatesRequest, DeleteProjectDatesCommand>
{
    public override void Configure()
    {
        Post("/projectmanagement/workspaces/{WorkspaceId}/projects/{ProjectId}/deletedates");
        Version(1);

        Description(b =>
        {
            b.WithName("DeleteProjectDatesV1")
                .ProducesProblemDetails(StatusCodes.Status412PreconditionFailed, Problems.ContentType)
                .ProducesProblemDetails(StatusCodes.Status428PreconditionRequired, Problems.ContentType);
        });

        Summary(s =>
        {
            s.Summary = "Deletes the dates of a project.";
            s.Description = "Deletes the dates of a project in a specific workspace.";
        });
    }

    public override DeleteProjectDatesCommand MapToMessage(DeleteProjectDatesRequest r)
    {
        return new DeleteProjectDatesCommand
        {
            ExpectedVersion = VersionPrecondition.FromIfMatch(r.IfMatch),
            ProjectId = r.ProjectId,
            WorkspaceId = r.WorkspaceId
        };
    }
}

public sealed class DeleteProjectDatesRequest
{
    [FromHeader("If-Match", IsRequired = false)]
    public string? IfMatch { get; init; }

    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
}
