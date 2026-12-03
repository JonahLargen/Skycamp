using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Http;

namespace Skycamp.ApiService.Features.TodoManagement.ToggleTodoComplete;

public sealed class ToggleTodoCompleteEndpoint : MessageEndpoint<ToggleTodoCompleteRequest, ToggleTodoCompleteResponse, ToggleTodoCompleteCommand, ToggleTodoCompleteResult>
{
    public override void Configure()
    {
        Post("/todomanagement/todos/{TodoId}/toggle-complete");
        Version(1);

        Description(b =>
        {
            b.WithName("ToggleTodoCompleteV1")
                .ProducesProblemDetails(StatusCodes.Status409Conflict, Problems.ContentType)
                .ProducesProblemDetails(StatusCodes.Status412PreconditionFailed, Problems.ContentType)
                .ProducesProblemDetails(StatusCodes.Status428PreconditionRequired, Problems.ContentType);
        });

        Summary(s =>
        {
            s.Summary = "Toggle todo completion";
            s.Description = "Moves a todo to the done column, or from there to the first open column.";
        });
    }

    public override ToggleTodoCompleteResponse MapFromResult(ToggleTodoCompleteResult e)
    {
        return new ToggleTodoCompleteResponse
        {
            IsCompleted = e.IsCompleted
        };
    }

    public override ToggleTodoCompleteCommand MapToMessage(ToggleTodoCompleteRequest r)
    {
        return new ToggleTodoCompleteCommand
        {
            ExpectedVersion = VersionPrecondition.FromIfMatch(r.IfMatch),
            TodoId = r.TodoId
        };
    }
}

public sealed record ToggleTodoCompleteRequest
{
    [FromHeader("If-Match", IsRequired = false)]
    public string? IfMatch { get; init; }

    public Guid TodoId { get; init; }
}

public sealed class ToggleTodoCompleteResponse
{
    public required bool IsCompleted { get; set; }
}
