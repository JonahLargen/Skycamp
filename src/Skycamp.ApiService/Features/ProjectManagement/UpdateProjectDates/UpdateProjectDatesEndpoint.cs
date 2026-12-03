using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Http;

namespace Skycamp.ApiService.Features.ProjectManagement.UpdateProjectDates;

public sealed class UpdateProjectDatesEndpoint : MessageEndpointWithoutResponse<UpdateProjectDatesRequest, UpdateProjectDatesCommand>
{
    public override void Configure()
    {
        Post("/projectmanagement/workspaces/{WorkspaceId}/projects/{ProjectId}/updatedates");
        Version(1);

        Description(b =>
        {
            b.WithName("UpdateProjectDatesV1")
                .ProducesProblemDetails(StatusCodes.Status412PreconditionFailed, Problems.ContentType)
                .ProducesProblemDetails(StatusCodes.Status428PreconditionRequired, Problems.ContentType);
        });

        Summary(s =>
        {
            s.Summary = "Updates the dates of a project.";
            s.Description = "Updates the dates of a project in a specific workspace.";
        });
    }

    public override UpdateProjectDatesCommand MapToMessage(UpdateProjectDatesRequest r)
    {
        return new UpdateProjectDatesCommand
        {
            ExpectedVersion = VersionPrecondition.FromIfMatch(r.IfMatch),
            ProjectId = r.ProjectId,
            WorkspaceId = r.WorkspaceId,
            StartDate = r.StartDate,
            EndDate = r.EndDate
        };
    }
}

public sealed class UpdateProjectDatesRequest
{
    [FromHeader("If-Match", IsRequired = false)]
    public string? IfMatch { get; init; }

    public Guid ProjectId { get; set; }
    public Guid WorkspaceId { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
}
