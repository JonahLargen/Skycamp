using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Security;

namespace Skycamp.ApiService.Features.TodoManagement.CreateTodo;

public sealed class CreateTodoEndpoint : MessageEndpoint<CreateTodoRequest, CreateTodoResponse, CreateTodoCommand, CreateTodoResult>
{
    public override void Configure()
    {
        Post("/todomanagement/projects/{ProjectId}/todos");
        Version(1);

        Description(b =>
        {
            b.WithName("CreateTodoV1");
        });

        Summary(s =>
        {
            s.Summary = "Create a new todo";
            s.Description = "Creates a new todo item in the project.";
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
            ProjectId = r.ProjectId,
            Text = r.Text,
            DueDate = r.DueDate,
            PrimaryAssigneeId = r.PrimaryAssigneeId,
            Notes = r.Notes,
            CreateUserName = User.GetRequiredUserName()
        };
    }
}

public sealed class CreateTodoRequest
{
    public Guid ProjectId { get; set; }
    public string Text { get; set; } = null!;
    public DateOnly? DueDate { get; set; }
    public string? PrimaryAssigneeId { get; set; }
    public string? Notes { get; set; }
}

public sealed class CreateTodoResponse
{
    public required Guid Id { get; set; }
}
