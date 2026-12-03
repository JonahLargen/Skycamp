using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Http;

namespace Skycamp.ApiService.Features.TodoManagement.UpdateTodo;

public sealed class UpdateTodoEndpoint : MessageEndpoint<UpdateTodoRequest, UpdateTodoResponse, UpdateTodoCommand, UpdateTodoResult>
{
    public override void Configure()
    {
        Put("/todomanagement/todos/{TodoId}");
        Version(1);

        Description(b =>
        {
            b.WithName("UpdateTodoV1")
                .ProducesProblemDetails(StatusCodes.Status412PreconditionFailed, Problems.ContentType)
                .ProducesProblemDetails(StatusCodes.Status428PreconditionRequired, Problems.ContentType);
        });

        Summary(s =>
        {
            s.Summary = "Update a todo";
            s.Description = "Updates an existing todo item.";
        });
    }

    public override UpdateTodoResponse MapFromResult(UpdateTodoResult e)
    {
        return new UpdateTodoResponse
        {
            Success = e.Success
        };
    }

    public override UpdateTodoCommand MapToMessage(UpdateTodoRequest r)
    {
        return new UpdateTodoCommand
        {
            ExpectedVersion = VersionPrecondition.FromIfMatch(r.IfMatch),
            TodoId = r.TodoId,
            Text = r.Text,
            DueDate = r.DueDate,
            PrimaryAssigneeId = r.PrimaryAssigneeId,
            Notes = r.Notes
        };
    }
}

public sealed class UpdateTodoRequest
{
    [FromHeader("If-Match", IsRequired = false)]
    public string? IfMatch { get; init; }

    public Guid TodoId { get; set; }
    public string Text { get; set; } = null!;
    public DateOnly? DueDate { get; set; }
    public string? PrimaryAssigneeId { get; set; }
    public string? Notes { get; set; }
}

public sealed class UpdateTodoResponse
{
    public required bool Success { get; set; }
}
