using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Http;

namespace Skycamp.ApiService.Features.TodoManagement.UpdateBoardColumn;

public sealed class UpdateBoardColumnEndpoint : MessageEndpointWithoutResponse<UpdateBoardColumnRequest, UpdateBoardColumnCommand>
{
    public override void Configure()
    {
        Put("/todomanagement/projects/{ProjectId}/board/columns/{ColumnId}");
        Version(1);

        Description(b =>
        {
            b.WithName("UpdateBoardColumnV1")
                .ProducesProblemDetails(StatusCodes.Status409Conflict, Problems.ContentType)
                .ProducesProblemDetails(StatusCodes.Status412PreconditionFailed, Problems.ContentType)
                .ProducesProblemDetails(StatusCodes.Status428PreconditionRequired, Problems.ContentType);
        });

        Summary(s =>
        {
            s.Summary = "Update a board column";
            s.Description = "Renames a column and sets or clears its work in progress limit.";
        });
    }

    public override UpdateBoardColumnCommand MapToMessage(UpdateBoardColumnRequest r)
    {
        return new UpdateBoardColumnCommand
        {
            ExpectedVersion = VersionPrecondition.FromIfMatch(r.IfMatch),
            ProjectId = r.ProjectId,
            ColumnId = r.ColumnId,
            Name = r.Name,
            WipLimit = r.WipLimit
        };
    }
}

public sealed record UpdateBoardColumnRequest
{
    [FromHeader("If-Match", IsRequired = false)]
    public string? IfMatch { get; init; }

    public Guid ProjectId { get; init; }
    public Guid ColumnId { get; init; }
    public string Name { get; init; } = null!;
    public int? WipLimit { get; init; }
}
