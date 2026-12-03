using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Errors;

namespace Skycamp.ApiService.Features.TodoManagement.CreateTodo;

public sealed class CreateTodoEndpoint : MessageEndpoint<CreateTodoRequest, CreateTodoResponse, CreateTodoCommand, CreateTodoResult>
{
    public override void Configure()
    {
        Post("/todomanagement/projects/{ProjectId}/todos");
        Version(1);

        Description(b =>
        {
            b.WithName("CreateTodoV1")
                .ProducesProblemDetails(StatusCodes.Status409Conflict, Problems.ContentType)
                .ProducesProblemDetails(StatusCodes.Status422UnprocessableEntity, Problems.ContentType);
        });

        Summary(s =>
        {
            s.Summary = "Create a new todo";
            s.Description = "Creates a new todo item at the end of a column, which is the first open one unless the request names another.";
        });
    }

    public override CreateTodoResponse MapFromResult(CreateTodoResult e)
    {
        return new CreateTodoResponse
        {
            Id = e.Id
        };
    }

    public override CreateTodoCommand MapToMessage(CreateTodoRequest r)
    {
        return new CreateTodoCommand
        {
            IdempotencyKey = r.IdempotencyKey,
            ProjectId = r.ProjectId,
            Text = r.Text,
            DueDate = r.DueDate,
            PrimaryAssigneeId = r.PrimaryAssigneeId,
            Notes = r.Notes,
            ColumnId = r.ColumnId
        };
    }
}

public sealed class CreateTodoRequest
{
    [FromHeader("Idempotency-Key", IsRequired = false)]
    public string? IdempotencyKey { get; init; }

    public Guid ProjectId { get; set; }
    public string Text { get; set; } = null!;
    public DateOnly? DueDate { get; set; }
    public string? PrimaryAssigneeId { get; set; }
    public string? Notes { get; set; }
    public Guid? ColumnId { get; init; }
}

public sealed class CreateTodoResponse
{
    public required Guid Id { get; set; }
}
