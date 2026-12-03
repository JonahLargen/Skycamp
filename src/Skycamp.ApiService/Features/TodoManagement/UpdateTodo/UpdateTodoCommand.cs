using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Http;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Messaging;
using Skycamp.Contracts.Events;

namespace Skycamp.ApiService.Features.TodoManagement.UpdateTodo;

public sealed record UpdateTodoCommand : ICommand<UpdateTodoResult>
{
    public required VersionPrecondition ExpectedVersion { get; init; }
    public required Guid TodoId { get; set; }
    public required string Text { get; set; }
    public DateOnly? DueDate { get; set; }
    public string? PrimaryAssigneeId { get; set; }
    public string? Notes { get; set; }
}

public sealed class UpdateTodoCommandValidator : AbstractValidator<UpdateTodoCommand>
{
    public UpdateTodoCommandValidator()
    {
        RuleFor(x => x.TodoId)
            .NotEmpty();

        RuleFor(x => x.Text)
            .NotEmpty()
            .MaximumLength(500);

        RuleFor(x => x.Notes)
            .MaximumLength(2000)
            .When(x => !string.IsNullOrEmpty(x.Notes));
    }
}

public sealed record UpdateTodoResult
{
    public required bool Success { get; set; }
}

public sealed class UpdateTodoCommandHandler(ApplicationDbContext dbContext, AccessGuard access, TimeProvider timeProvider) : ICommandHandler<UpdateTodoCommand, UpdateTodoResult>
{
    public async Task<UpdateTodoResult> ExecuteAsync(UpdateTodoCommand command, CancellationToken ct = default)
    {
        var (project, _, user) = await access.RequireProjectOfTodoAsync(command.TodoId, Permission.EditTodos, ct);

        if (project.ArchivedUtc != null)
        {
            throw new DomainException(ProjectErrors.Archived);
        }

        var todo = await dbContext.Todos.FirstOrDefaultAsync(t => t.Id == command.TodoId, ct)
            ?? throw new DomainException(TodoErrors.NotFound);

        command.ExpectedVersion.Require(todo.RowVersion);

        var primaryAssigneeId = string.IsNullOrEmpty(command.PrimaryAssigneeId) ? null : command.PrimaryAssigneeId;

        // An assignee who has since left the project may stay, so that the rest of the todo remains editable.
        var newAssignee = primaryAssigneeId is null || primaryAssigneeId == todo.PrimaryAssigneeId
            ? null
            : await dbContext.ProjectUsers
                .Where(pu => pu.ProjectId == project.Id && pu.UserId == primaryAssigneeId)
                .Select(pu => pu.User)
                .FirstOrDefaultAsync(ct)
                ?? throw new DomainException(TodoErrors.AssigneeNotMember);

        var oldText = todo.Text;
        var oldDueDate = todo.DueDate;
        var oldAssigneeId = todo.PrimaryAssigneeId;

        todo.Text = command.Text.Trim();
        todo.DueDate = command.DueDate;
        todo.PrimaryAssigneeId = primaryAssigneeId;
        todo.Notes = command.Notes?.Trim();
        todo.LastUpdatedUtc = timeProvider.GetUtcNow().UtcDateTime;

        if (oldText != todo.Text)
        {
            dbContext.OutboxMessages.Add(OutboxMessage.Create(new TodoTextEditedEventV1
            {
                EventId = Guid.CreateVersion7(),
                OccurredUtc = todo.LastUpdatedUtc,
                WorkspaceId = project.WorkspaceId,
                ProjectId = project.Id,
                ProjectName = project.Name,
                ActorUserId = user.Id,
                ActorDisplayName = user.DisplayName,
                TodoId = todo.Id,
                OldText = oldText,
                NewText = todo.Text
            }));
        }

        if (oldDueDate != todo.DueDate)
        {
            dbContext.OutboxMessages.Add(OutboxMessage.Create(new TodoDueDateChangedEventV1
            {
                EventId = Guid.CreateVersion7(),
                OccurredUtc = todo.LastUpdatedUtc,
                WorkspaceId = project.WorkspaceId,
                ProjectId = project.Id,
                ProjectName = project.Name,
                ActorUserId = user.Id,
                ActorDisplayName = user.DisplayName,
                TodoId = todo.Id,
                Text = todo.Text,
                OldDueDate = oldDueDate,
                NewDueDate = todo.DueDate
            }));
        }

        if (newAssignee is not null)
        {
            dbContext.OutboxMessages.Add(OutboxMessage.Create(new TodoAssignedEventV1
            {
                EventId = Guid.CreateVersion7(),
                OccurredUtc = todo.LastUpdatedUtc,
                WorkspaceId = project.WorkspaceId,
                ProjectId = project.Id,
                ProjectName = project.Name,
                ActorUserId = user.Id,
                ActorDisplayName = user.DisplayName,
                TodoId = todo.Id,
                Text = todo.Text,
                OldAssigneeId = oldAssigneeId,
                AssigneeId = newAssignee.Id,
                AssigneeDisplayName = newAssignee.DisplayName
            }));
        }

        await dbContext.SaveChangesAsync(ct);

        return new UpdateTodoResult
        {
            Success = true
        };
    }
}
