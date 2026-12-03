using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Http;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Messaging;
using Skycamp.Contracts.Events;

namespace Skycamp.ApiService.Features.TodoManagement.DeleteTodo;

public sealed record DeleteTodoCommand : ICommand<DeleteTodoResult>
{
    public required VersionPrecondition ExpectedVersion { get; init; }
    public required Guid TodoId { get; set; }
}

public sealed class DeleteTodoCommandValidator : AbstractValidator<DeleteTodoCommand>
{
    public DeleteTodoCommandValidator()
    {
        RuleFor(x => x.TodoId)
            .NotEmpty();
    }
}

public sealed record DeleteTodoResult
{
    public required bool Success { get; set; }
}

public sealed class DeleteTodoCommandHandler(ApplicationDbContext dbContext, AccessGuard access, TimeProvider timeProvider) : ICommandHandler<DeleteTodoCommand, DeleteTodoResult>
{
    public async Task<DeleteTodoResult> ExecuteAsync(DeleteTodoCommand command, CancellationToken ct = default)
    {
        var (project, _, user) = await access.RequireProjectOfTodoAsync(command.TodoId, Permission.EditTodos, ct);

        if (project.ArchivedUtc != null)
        {
            throw new DomainException(ProjectErrors.Archived);
        }

        var todo = await dbContext.Todos.FirstOrDefaultAsync(t => t.Id == command.TodoId, ct)
            ?? throw new DomainException(TodoErrors.NotFound);

        command.ExpectedVersion.Require(todo.RowVersion);

        dbContext.Todos.Remove(todo);
        dbContext.OutboxMessages.Add(OutboxMessage.Create(new TodoDeletedEventV1
        {
            EventId = Guid.CreateVersion7(),
            OccurredUtc = timeProvider.GetUtcNow().UtcDateTime,
            WorkspaceId = project.WorkspaceId,
            ProjectId = project.Id,
            ProjectName = project.Name,
            ActorUserId = user.Id,
            ActorDisplayName = user.DisplayName,
            TodoId = todo.Id,
            Text = todo.Text
        }));

        await dbContext.SaveChangesAsync(ct);

        return new DeleteTodoResult
        {
            Success = true
        };
    }
}
