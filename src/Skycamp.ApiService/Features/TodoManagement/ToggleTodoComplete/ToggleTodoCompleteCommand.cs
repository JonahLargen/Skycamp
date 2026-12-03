using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Boards;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Http;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Messaging;
using Skycamp.Contracts.Events;

namespace Skycamp.ApiService.Features.TodoManagement.ToggleTodoComplete;

public sealed record ToggleTodoCompleteCommand : ICommand<ToggleTodoCompleteResult>
{
    public required VersionPrecondition ExpectedVersion { get; init; }
    public required Guid TodoId { get; set; }
}

public sealed class ToggleTodoCompleteCommandValidator : AbstractValidator<ToggleTodoCompleteCommand>
{
    public ToggleTodoCompleteCommandValidator()
    {
        RuleFor(x => x.TodoId)
            .NotEmpty();
    }
}

public sealed record ToggleTodoCompleteResult
{
    public required bool IsCompleted { get; set; }
}

public sealed class ToggleTodoCompleteCommandHandler(ApplicationDbContext dbContext, AccessGuard access, CardPlacement placement, TimeProvider timeProvider) : ICommandHandler<ToggleTodoCompleteCommand, ToggleTodoCompleteResult>
{
    public async Task<ToggleTodoCompleteResult> ExecuteAsync(ToggleTodoCompleteCommand command, CancellationToken ct = default)
    {
        await placement.LockBoardOfTodoAsync(command.TodoId, ct);

        var (project, _, user) = await access.RequireProjectOfTodoAsync(command.TodoId, Permission.EditTodos, ct);

        if (project.ArchivedUtc != null)
        {
            throw new DomainException(ProjectErrors.Archived);
        }

        var todo = await dbContext.Todos.FirstOrDefaultAsync(t => t.Id == command.TodoId, ct)
            ?? throw new DomainException(TodoErrors.NotFound);

        command.ExpectedVersion.Require(todo.RowVersion);

        var now = timeProvider.GetUtcNow().UtcDateTime;

        var column = todo.IsCompleted
            ? await placement.GetFirstOpenColumnAsync(project.Id, ct)
            : await placement.GetDoneColumnAsync(project.Id, ct);

        await placement.RequireRoomAsync(column, added: 1, ct);

        todo.Place(column, await placement.RankAtEndAsync(column.Id, todo, ct), now);

        if (todo.IsCompleted)
        {
            dbContext.OutboxMessages.Add(OutboxMessage.Create(new TodoCompletedEventV1
            {
                EventId = Guid.CreateVersion7(),
                OccurredUtc = now,
                WorkspaceId = project.WorkspaceId,
                ProjectId = project.Id,
                ProjectName = project.Name,
                ActorUserId = user.Id,
                ActorDisplayName = user.DisplayName,
                TodoId = todo.Id,
                Text = todo.Text
            }));
        }
        else
        {
            dbContext.OutboxMessages.Add(OutboxMessage.Create(new TodoUncompletedEventV1
            {
                EventId = Guid.CreateVersion7(),
                OccurredUtc = now,
                WorkspaceId = project.WorkspaceId,
                ProjectId = project.Id,
                ProjectName = project.Name,
                ActorUserId = user.Id,
                ActorDisplayName = user.DisplayName,
                TodoId = todo.Id,
                Text = todo.Text
            }));
        }

        await dbContext.SaveChangesAsync(ct);

        return new ToggleTodoCompleteResult
        {
            IsCompleted = todo.IsCompleted
        };
    }
}
