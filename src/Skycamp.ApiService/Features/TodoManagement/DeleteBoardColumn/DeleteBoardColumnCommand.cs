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

namespace Skycamp.ApiService.Features.TodoManagement.DeleteBoardColumn;

public sealed record DeleteBoardColumnCommand : ICommand
{
    public required VersionPrecondition ExpectedVersion { get; init; }
    public required Guid ProjectId { get; init; }
    public required Guid ColumnId { get; init; }
    public required Guid TargetColumnId { get; init; }
}

public sealed class DeleteBoardColumnCommandValidator : AbstractValidator<DeleteBoardColumnCommand>
{
    public DeleteBoardColumnCommandValidator()
    {
        RuleFor(x => x.ProjectId)
            .NotEmpty();

        RuleFor(x => x.ColumnId)
            .NotEmpty();

        RuleFor(x => x.TargetColumnId)
            .NotEmpty();
    }
}

// The target is always required and open. That keeps at least one open column, and no todo is completed by this.
public sealed class DeleteBoardColumnCommandHandler(ApplicationDbContext dbContext, AccessGuard access, CardPlacement placement, TimeProvider timeProvider)
    : ICommandHandler<DeleteBoardColumnCommand>
{
    public async Task ExecuteAsync(DeleteBoardColumnCommand command, CancellationToken ct = default)
    {
        await placement.LockBoardAsync(command.ProjectId, ct);

        var (project, _, user) = await access.RequireProjectAsync(command.ProjectId, Permission.ManageBoard, ct);

        if (project.ArchivedUtc != null)
        {
            throw new DomainException(ProjectErrors.Archived);
        }

        var from = await placement.GetColumnAsync(project.Id, command.ColumnId, ct);

        command.ExpectedVersion.Require(from.RowVersion);

        if (from.IsDone)
        {
            throw new DomainException(BoardErrors.DoneColumnProtected);
        }

        if (command.TargetColumnId == from.Id)
        {
            throw new DomainException(BoardErrors.OtherColumnRequired);
        }

        var to = await placement.GetColumnAsync(project.Id, command.TargetColumnId, ct);

        if (to.IsDone)
        {
            throw new DomainException(BoardErrors.OpenColumnRequired);
        }

        var todos = await dbContext.Todos.Where(t => t.ColumnId == from.Id).OrderBy(t => t.Rank).ToListAsync(ct);

        await placement.RequireRoomAsync(to, todos.Count, ct);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var ranks = await placement.RanksAtEndAsync(to.Id, todos.Count, ct);

        foreach (var (todo, rank) in todos.Zip(ranks))
        {
            todo.Place(to, rank, now);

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
                ChangedCompletion = false
            }));
        }

        dbContext.BoardColumns.Remove(from);

        await dbContext.SaveChangesAsync(ct);
    }
}
