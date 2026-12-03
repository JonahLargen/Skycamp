using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Errors;

namespace Skycamp.ApiService.Features.TodoManagement.ReorderBoardColumns;

public sealed class ReorderBoardColumnsEndpoint : MessageEndpointWithoutResponse<ReorderBoardColumnsRequest, ReorderBoardColumnsCommand>
{
    public override void Configure()
    {
        Put("/todomanagement/projects/{ProjectId}/board/column-order");
        Version(1);

        Description(b =>
        {
            b.WithName("ReorderBoardColumnsV1")
                .ProducesProblemDetails(StatusCodes.Status409Conflict, Problems.ContentType);
        });

        Summary(s =>
        {
            s.Summary = "Reorder the board columns";
            s.Description = "Sets the order of the columns. The request names every column of the board once.";
        });
    }

    public override ReorderBoardColumnsCommand MapToMessage(ReorderBoardColumnsRequest r)
    {
        return new ReorderBoardColumnsCommand
        {
            ProjectId = r.ProjectId,
            ColumnIds = r.ColumnIds
        };
    }
}

public sealed record ReorderBoardColumnsRequest
{
    public Guid ProjectId { get; init; }
    public List<Guid> ColumnIds { get; init; } = [];
}
