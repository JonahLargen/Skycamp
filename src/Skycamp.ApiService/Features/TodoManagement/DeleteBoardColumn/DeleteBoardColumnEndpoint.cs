using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Http;

namespace Skycamp.ApiService.Features.TodoManagement.DeleteBoardColumn;

public sealed class DeleteBoardColumnEndpoint : MessageEndpointWithoutResponse<DeleteBoardColumnRequest, DeleteBoardColumnCommand>
{
    public override void Configure()
    {
        Delete("/todomanagement/projects/{ProjectId}/board/columns/{ColumnId}");
        Version(1);

        Description(b =>
        {
            b.WithName("DeleteBoardColumnV1")
                .ProducesProblemDetails(StatusCodes.Status409Conflict, Problems.ContentType)
                .ProducesProblemDetails(StatusCodes.Status412PreconditionFailed, Problems.ContentType)
                .ProducesProblemDetails(StatusCodes.Status428PreconditionRequired, Problems.ContentType);
        });

        Summary(s =>
        {
            s.Summary = "Delete a board column";
            s.Description = "Moves the todos of a column to the end of the target column and deletes it. Neither may be the done column.";
        });
    }

    public override DeleteBoardColumnCommand MapToMessage(DeleteBoardColumnRequest r)
    {
        return new DeleteBoardColumnCommand
        {
            ExpectedVersion = VersionPrecondition.FromIfMatch(r.IfMatch),
            ProjectId = r.ProjectId,
            ColumnId = r.ColumnId,
            TargetColumnId = r.TargetColumnId
        };
    }
}

public sealed record DeleteBoardColumnRequest
{
    [FromHeader("If-Match", IsRequired = false)]
    public string? IfMatch { get; init; }

    public Guid ProjectId { get; init; }
    public Guid ColumnId { get; init; }

    [QueryParam]
    public Guid TargetColumnId { get; init; }
}
