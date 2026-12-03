using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Boards;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;
using Skycamp.ApiService.Data.Messaging;
using Skycamp.ApiService.Data.ProjectManagement;
using Skycamp.Contracts.Events;

namespace Skycamp.ApiService.Features.TodoManagement.CreateTodo;

public sealed record CreateTodoCommand : ICommand<CreateTodoResult>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; }
    public required Guid ProjectId { get; set; }
    public required string Text { get; set; }
    public DateOnly? DueDate { get; set; }
    public string? PrimaryAssigneeId { get; set; }
    public string? Notes { get; set; }
    public Guid? ColumnId { get; init; }
}

public sealed class CreateTodoCommandValidator : AbstractValidator<CreateTodoCommand>
{
    public CreateTodoCommandValidator()
    {
        RuleFor(x => x.ProjectId)
            .NotEmpty();

        RuleFor(x => x.Text)
            .NotEmpty()
            .MaximumLength(500);

        RuleFor(x => x.Notes)
            .MaximumLength(2000)
            .When(x => !string.IsNullOrEmpty(x.Notes));
    }
}

public sealed record CreateTodoResult
{
    public required Guid Id { get; set; }
}

public sealed class CreateTodoCommandHandler(ApplicationDbContext dbContext, AccessGuard access, CardPlacement placement, TimeProvider timeProvider) : ICommandHandler<CreateTodoCommand, CreateTodoResult>
{
    public async Task<CreateTodoResult> ExecuteAsync(CreateTodoCommand command, CancellationToken ct = default)
    {
        await placement.LockBoardAsync(command.ProjectId, ct);

        var (project, _, user) = await access.RequireProjectAsync(command.ProjectId, Permission.EditTodos, ct);

        if (project.ArchivedUtc != null)
        {
            throw new DomainException(ProjectErrors.Archived);
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;

        ApplicationUser? primaryAssignee = null;

        if (!string.IsNullOrEmpty(command.PrimaryAssigneeId))
        {
            primaryAssignee = await dbContext.ProjectUsers
                .Where(pu => pu.ProjectId == project.Id && pu.UserId == command.PrimaryAssigneeId)
                .Select(pu => pu.User)
                .FirstOrDefaultAsync(ct)
                ?? throw new DomainException(TodoErrors.AssigneeNotMember);
        }

        var column = command.ColumnId is { } columnId
            ? await placement.GetColumnAsync(project.Id, columnId, ct)
            : await placement.GetFirstOpenColumnAsync(project.Id, ct);

        if (column.IsDone)
        {
            throw new DomainException(BoardErrors.OpenColumnRequired);
        }

        await placement.RequireRoomAsync(column, added: 1, ct);

        var todo = new Todo
        {
            ProjectId = project.Id,
            ColumnId = column.Id,
            Rank = await placement.RankAtEndAsync(column.Id, moving: null, ct),
            Text = command.Text.Trim(),
            DueDate = command.DueDate,
            PrimaryAssigneeId = primaryAssignee?.Id,
            Notes = command.Notes?.Trim(),
            CreateUserId = user.Id,
            CreatedUtc = now,
            LastUpdatedUtc = now
        };

        dbContext.Todos.Add(todo);
        dbContext.OutboxMessages.Add(OutboxMessage.Create(new TodoCreatedEventV1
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
            DueDate = todo.DueDate,
            PrimaryAssigneeId = todo.PrimaryAssigneeId,
            PrimaryAssigneeDisplayName = primaryAssignee?.DisplayName,
            Notes = todo.Notes
        }));

        await dbContext.SaveChangesAsync(ct);

        return new CreateTodoResult
        {
            Id = todo.Id
        };
    }
}
