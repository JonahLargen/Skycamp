using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;
using Skycamp.ApiService.Data.Messaging;
using Skycamp.Contracts.Events;

namespace Skycamp.ApiService.Features.TodoManagement.DeleteTodo;

public sealed record DeleteTodoCommand : ICommand<DeleteTodoResult>
{
    public required Guid TodoId { get; set; }
    public required string DeleteUserName { get; set; }
}

public sealed class DeleteTodoCommandValidator : AbstractValidator<DeleteTodoCommand>
{
    public DeleteTodoCommandValidator()
    {
        RuleFor(x => x.TodoId)
            .NotEmpty();

        RuleFor(x => x.DeleteUserName)
            .NotEmpty();
    }
}

public sealed record DeleteTodoResult
{
    public required bool Success { get; set; }
}

public sealed class DeleteTodoCommandHandler(ApplicationDbContext dbContext, UserManager<ApplicationUser> userManager, TimeProvider timeProvider) : FastEndpoints.CommandHandler<DeleteTodoCommand, DeleteTodoResult>, ICommandHandler<DeleteTodoCommand, DeleteTodoResult>
{
    public override async Task<DeleteTodoResult> ExecuteAsync(DeleteTodoCommand command, CancellationToken ct = default)
    {
        var deleteUser = await userManager.FindByNameAsync(command.DeleteUserName);

        if (deleteUser == null)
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
            .FirstOrDefaultAsync(pu => pu.ProjectId == todo.ProjectId && pu.UserId == deleteUser.Id, ct);

        if (projectUser is not { RoleName: "Owner" or "Admin" or "Member" })
        {
            ThrowError("You do not have access to delete todos in this project", statusCode: 403);
        }

        var outboxMessage = OutboxMessage.Create(new TodoDeletedEventV1()
        {
            EventId = Guid.CreateVersion7(),
            OccurredUtc = timeProvider.GetUtcNow().UtcDateTime,
            WorkspaceId = todo.Project.WorkspaceId,
            ProjectId = todo.ProjectId,
            ProjectName = todo.Project.Name,
            ActorUserId = deleteUser.Id,
            ActorDisplayName = deleteUser.DisplayName,
            TodoId = todo.Id,
            Text = todo.Text
        });

        dbContext.Todos.Remove(todo);
        await dbContext.OutboxMessages.AddAsync(outboxMessage, ct);

        try
        {
            await dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            ThrowError("Todo was updated by another process. Please retry.", statusCode: 409);
        }

        return new DeleteTodoResult
        {
            Success = true
        };
    }
}
