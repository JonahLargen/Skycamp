using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Security;

namespace Skycamp.ApiService.Features.TodoManagement.DeleteTodo;

public sealed class DeleteTodoEndpoint : MessageEndpoint<DeleteTodoRequest, DeleteTodoResponse, DeleteTodoCommand, DeleteTodoResult>
{
    public override void Configure()
    {
        Delete("/todomanagement/todos/{TodoId}");
        Version(1);

        Description(b =>
        {
            b.WithName("DeleteTodoV1");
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
            TodoId = r.TodoId,
            DeleteUserName = User.GetRequiredUserName()
        };
    }
}

public sealed record DeleteTodoRequest
{
    public Guid TodoId { get; init; }
}

public sealed class DeleteTodoResponse
{
    public required bool Success { get; set; }
}
