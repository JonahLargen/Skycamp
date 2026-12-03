using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Http;

namespace Skycamp.ApiService.Features.TodoManagement.DeleteTodo;

public sealed class DeleteTodoEndpoint : MessageEndpoint<DeleteTodoRequest, DeleteTodoResponse, DeleteTodoCommand, DeleteTodoResult>
{
    public override void Configure()
    {
        Delete("/todomanagement/todos/{TodoId}");
        Version(1);

        Description(b =>
        {
            b.WithName("DeleteTodoV1")
                .ProducesProblemDetails(StatusCodes.Status412PreconditionFailed, Problems.ContentType)
                .ProducesProblemDetails(StatusCodes.Status428PreconditionRequired, Problems.ContentType);
        });

        Summary(s =>
        {
            s.Summary = "Delete a todo";
            s.Description = "Deletes an existing todo item.";
        });
    }

    public override DeleteTodoResponse MapFromResult(DeleteTodoResult e)
    {
        return new DeleteTodoResponse
        {
            Success = e.Success
        };
    }

    public override DeleteTodoCommand MapToMessage(DeleteTodoRequest r)
    {
        return new DeleteTodoCommand
        {
            ExpectedVersion = VersionPrecondition.FromIfMatch(r.IfMatch),
            TodoId = r.TodoId
        };
    }
}

public sealed record DeleteTodoRequest
{
    [FromHeader("If-Match", IsRequired = false)]
    public string? IfMatch { get; init; }

    public Guid TodoId { get; init; }
}

public sealed class DeleteTodoResponse
{
    public required bool Success { get; set; }
}
