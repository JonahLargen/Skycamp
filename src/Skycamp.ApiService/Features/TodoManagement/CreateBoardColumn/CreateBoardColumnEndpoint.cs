using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Errors;

namespace Skycamp.ApiService.Features.TodoManagement.CreateBoardColumn;

public sealed class CreateBoardColumnEndpoint : MessageEndpoint<CreateBoardColumnRequest, CreateBoardColumnResponse, CreateBoardColumnCommand, CreateBoardColumnResult>
{
    public override void Configure()
    {
        Post("/todomanagement/projects/{ProjectId}/board/columns");
        Version(1);

        Description(b =>
        {
            b.WithName("CreateBoardColumnV1")
                .ProducesProblemDetails(StatusCodes.Status409Conflict, Problems.ContentType)
                .ProducesProblemDetails(StatusCodes.Status422UnprocessableEntity, Problems.ContentType);
        });

        Summary(s =>
        {
            s.Summary = "Create a board column";
            s.Description = "Adds a column at the end of the board, or ahead of the done column when that is the last one.";
        });
    }

    public override CreateBoardColumnResponse MapFromResult(CreateBoardColumnResult e)
    {
        return new CreateBoardColumnResponse
        {
            Id = e.Id
        };
    }

    public override CreateBoardColumnCommand MapToMessage(CreateBoardColumnRequest r)
    {
        return new CreateBoardColumnCommand
        {
            IdempotencyKey = r.IdempotencyKey,
            ProjectId = r.ProjectId,
            Name = r.Name,
            WipLimit = r.WipLimit
        };
    }
}

public sealed record CreateBoardColumnRequest
{
    [FromHeader("Idempotency-Key", IsRequired = false)]
    public string? IdempotencyKey { get; init; }

    public Guid ProjectId { get; init; }
    public string Name { get; init; } = null!;
    public int? WipLimit { get; init; }
}

public sealed record CreateBoardColumnResponse
{
    public required Guid Id { get; init; }
}
