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

namespace Skycamp.ApiService.Features.TodoManagement.MoveTodo;

public sealed record MoveTodoCommand : ICommand<MoveTodoResult>
{
    public required VersionPrecondition ExpectedVersion { get; init; }
    public required Guid TodoId { get; init; }
    public required Guid ColumnId { get; init; }
    public Guid? PreviousTodoId { get; init; }
    public Guid? NextTodoId { get; init; }
}

public sealed class MoveTodoCommandValidator : AbstractValidator<MoveTodoCommand>
{
    public MoveTodoCommandValidator()
    {
        RuleFor(x => x.TodoId)
            .NotEmpty();

        RuleFor(x => x.ColumnId)
            .NotEmpty();

        RuleFor(x => x.PreviousTodoId)
            .NotEqual(x => x.TodoId);

        RuleFor(x => x.NextTodoId)
            .NotEqual(x => x.TodoId);
    }
}

public sealed record MoveTodoResult(byte[] RowVersion, bool IsCompleted);

public sealed class MoveTodoCommandHandler(ApplicationDbContext dbContext, AccessGuard access, CardPlacement placement, TimeProvider timeProvider)
    : ICommandHandler<MoveTodoCommand, MoveTodoResult>
{
    public async Task<MoveTodoResult> ExecuteAsync(MoveTodoCommand command, CancellationToken ct = default)
    {
        await placement.LockBoardOfTodoAsync(command.TodoId, ct);

        var (project, _, user) = await access.RequireProjectOfTodoAsync(command.TodoId, Permission.EditTodos, ct);

        if (project.ArchivedUtc != null)
        {
            throw new DomainException(ProjectErrors.Archived);
        }

        var todo = await dbContext.Todos.Include(t => t.Column).FirstOrDefaultAsync(t => t.Id == command.TodoId, ct)
            ?? throw new DomainException(TodoErrors.NotFound);

        command.ExpectedVersion.Require(todo.RowVersion);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var from = todo.Column;
        var to = await placement.GetColumnAsync(project.Id, command.ColumnId, ct);

        if (to.Id != from.Id)
        {
            await placement.RequireRoomAsync(to, added: 1, ct);
        }

        var rank = await placement.RankNextToAsync(to.Id, todo, command.PreviousTodoId, command.NextTodoId, ct);
        var changedCompletion = todo.Place(to, rank, now);

        dbContext.OutboxMessages.Add(OutboxMessage.Create(new TodoMovedEventV1
        {
            EventId = Guid.CreateVersion7(),
            OccurredUtc = now,
            WorkspaceId = project.WorkspaceId,
            ProjectId = project.Id,
            ProjectName = project.Name,
            ActorUserId = user.Id,
            ActorDisplayName = user.DisplayName,
            TodoId = todo.Id,
            Text = todo.Text,
            FromColumnId = from.Id,
            FromColumnName = from.Name,
            ToColumnId = to.Id,
            ToColumnName = to.Name,
            ChangedCompletion = changedCompletion
        }));

        if (changedCompletion)
        {
            dbContext.OutboxMessages.Add(todo.IsCompleted
                ? OutboxMessage.Create(new TodoCompletedEventV1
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
                })
                : OutboxMessage.Create(new TodoUncompletedEventV1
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

        return new MoveTodoResult(todo.RowVersion, todo.IsCompleted);
    }
}
