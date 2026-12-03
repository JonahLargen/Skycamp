using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Http;

namespace Skycamp.ApiService.Features.TodoManagement.MoveTodo;

public sealed class MoveTodoEndpoint : MessageEndpoint<MoveTodoRequest, MoveTodoResponse, MoveTodoCommand, MoveTodoResult>
{
    public override void Configure()
    {
        Post("/todomanagement/todos/{TodoId}/move");
        Version(1);

        Description(b =>
        {
            b.WithName("MoveTodoV1")
                .ProducesProblemDetails(StatusCodes.Status409Conflict, Problems.ContentType)
                .ProducesProblemDetails(StatusCodes.Status412PreconditionFailed, Problems.ContentType)
                .ProducesProblemDetails(StatusCodes.Status428PreconditionRequired, Problems.ContentType);
        });

        Summary(s =>
        {
            s.Summary = "Move a todo on the board";
            s.Description = "Places a todo in a column after the previous or before the next todo given, or at the end when neither is. The done column completes it.";
        });
    }

    public override MoveTodoResponse MapFromResult(MoveTodoResult e)
    {
        return new MoveTodoResponse
        {
            Version = EntityVersion.Format(e.RowVersion),
            IsCompleted = e.IsCompleted
        };
    }

    public override MoveTodoCommand MapToMessage(MoveTodoRequest r)
    {
        return new MoveTodoCommand
        {
            ExpectedVersion = VersionPrecondition.FromIfMatch(r.IfMatch),
            TodoId = r.TodoId,
            ColumnId = r.ColumnId,
            PreviousTodoId = r.PreviousTodoId,
            NextTodoId = r.NextTodoId
        };
    }
}

public sealed record MoveTodoRequest
{
    [FromHeader("If-Match", IsRequired = false)]
    public string? IfMatch { get; init; }

    public Guid TodoId { get; init; }
    public Guid ColumnId { get; init; }
    public Guid? PreviousTodoId { get; init; }
    public Guid? NextTodoId { get; init; }
}

public sealed record MoveTodoResponse
{
    public required string Version { get; init; }
    public required bool IsCompleted { get; init; }
}
