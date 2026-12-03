using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;
using Skycamp.ApiService.Data.Messaging;
using Skycamp.Contracts.Events;

namespace Skycamp.ApiService.Features.TodoManagement.UpdateTodo;

public sealed record UpdateTodoCommand : ICommand<UpdateTodoResult>
{
    public required Guid TodoId { get; set; }
    public required string Text { get; set; }
    public DateOnly? DueDate { get; set; }
    public string? PrimaryAssigneeId { get; set; }
    public string? Notes { get; set; }
    public required string UpdateUserName { get; set; }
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

        RuleFor(x => x.UpdateUserName)
            .NotEmpty();
    }
}

public sealed record UpdateTodoResult
{
    public required bool Success { get; set; }
}

public sealed class UpdateTodoCommandHandler(ApplicationDbContext dbContext, UserManager<ApplicationUser> userManager, TimeProvider timeProvider) : FastEndpoints.CommandHandler<UpdateTodoCommand, UpdateTodoResult>, ICommandHandler<UpdateTodoCommand, UpdateTodoResult>
{
    public override async Task<UpdateTodoResult> ExecuteAsync(UpdateTodoCommand command, CancellationToken ct = default)
    {
        var updateUser = await userManager.FindByNameAsync(command.UpdateUserName);

        if (updateUser == null)
        {
            ThrowError("User does not exist", statusCode: 500);
        }

        var todo = await dbContext.Todos
            .Include(t => t.Project)
            .FirstOrDefaultAsync(t => t.Id == command.TodoId, ct);

        if (todo == null)
        {
            ThrowError("Todo does not exist", statusCode: 404);
        }

        var projectUser = await dbContext.ProjectUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(pu => pu.ProjectId == todo.ProjectId && pu.UserId == updateUser.Id, ct);

        if (projectUser is not { RoleName: "Owner" or "Admin" or "Member" })
        {
            ThrowError("You do not have access to update todos in this project", statusCode: 403);
        }

        var primaryAssigneeId = string.IsNullOrEmpty(command.PrimaryAssigneeId) ? null : command.PrimaryAssigneeId;

        // An assignee who has since left the project may stay, so that the rest of the todo remains editable.
        if (primaryAssigneeId != null && primaryAssigneeId != todo.PrimaryAssigneeId)
        {
            var isProjectMember = await dbContext.ProjectUsers
                .AnyAsync(pu => pu.ProjectId == todo.ProjectId && pu.UserId == primaryAssigneeId, ct);

            if (!isProjectMember)
            {
                ThrowError("Assignee must be a member of the project", statusCode: 400);
            }
        }

        var oldText = todo.Text;
        var oldDueDate = todo.DueDate;

        todo.Text = command.Text.Trim();
        todo.DueDate = command.DueDate;
        todo.PrimaryAssigneeId = primaryAssigneeId;
        todo.Notes = command.Notes?.Trim();
        todo.LastUpdatedUtc = timeProvider.GetUtcNow().UtcDateTime;

        dbContext.Todos.Update(todo);

        // Publish events for changes
        if (oldText != todo.Text)
        {
            var textEditedEvent = OutboxMessage.Create(new TodoTextEditedEventV1()
            {
                EventId = Guid.CreateVersion7(),
                OccurredUtc = todo.LastUpdatedUtc,
                WorkspaceId = todo.Project.WorkspaceId,
                ProjectId = todo.ProjectId,
                ProjectName = todo.Project.Name,
                ActorUserId = updateUser.Id,
                ActorDisplayName = updateUser.DisplayName,
                TodoId = todo.Id,
                OldText = oldText,
                NewText = todo.Text
            });

            await dbContext.OutboxMessages.AddAsync(textEditedEvent, ct);
        }

        if (oldDueDate != todo.DueDate)
        {
            var dueDateChangedEvent = OutboxMessage.Create(new TodoDueDateChangedEventV1()
            {
                EventId = Guid.CreateVersion7(),
                OccurredUtc = todo.LastUpdatedUtc,
                WorkspaceId = todo.Project.WorkspaceId,
                ProjectId = todo.ProjectId,
                ProjectName = todo.Project.Name,
                ActorUserId = updateUser.Id,
                ActorDisplayName = updateUser.DisplayName,
                TodoId = todo.Id,
                Text = todo.Text,
                OldDueDate = oldDueDate,
                NewDueDate = todo.DueDate
            });

            await dbContext.OutboxMessages.AddAsync(dueDateChangedEvent, ct);
        }

        try
        {
            await dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            ThrowError("Todo was updated by another process. Please retry.", statusCode: 409);
        }

        return new UpdateTodoResult
        {
            Success = true
        };
    }
}
