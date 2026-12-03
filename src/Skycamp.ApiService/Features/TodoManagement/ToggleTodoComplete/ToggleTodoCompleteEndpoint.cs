using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Security;

namespace Skycamp.ApiService.Features.TodoManagement.ToggleTodoComplete;

public sealed class ToggleTodoCompleteEndpoint : MessageEndpointWithoutRequest<ToggleTodoCompleteResponse, ToggleTodoCompleteCommand, ToggleTodoCompleteResult>
{
    public override void Configure()
    {
        Post("/todomanagement/todos/{TodoId}/toggle-complete");
        Version(1);

        Description(b =>
        {
            b.WithName("ToggleTodoCompleteV1");
        });

        Summary(s =>
        {
            s.Summary = "Toggle todo completion";
            s.Description = "Toggles the completion status of a todo item.";
        });
    }

    public override ToggleTodoCompleteResponse MapFromResult(ToggleTodoCompleteResult e)
    {
        return new ToggleTodoCompleteResponse
        {
            IsCompleted = e.IsCompleted
        };
    }

    public override ToggleTodoCompleteCommand MapToMessage()
    {
        return new ToggleTodoCompleteCommand
        {
            TodoId = Route<Guid>("TodoId"),
            UserName = User.GetUserName()!
        };
    }
}

public sealed class ToggleTodoCompleteResponse
{
    public required bool IsCompleted { get; set; }
}
