using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Boards;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;

namespace Skycamp.ApiService.Features.TodoManagement.ReorderBoardColumns;

public sealed record ReorderBoardColumnsCommand : ICommand
{
    public required Guid ProjectId { get; init; }
    public required IReadOnlyList<Guid> ColumnIds { get; init; }
}

public sealed class ReorderBoardColumnsCommandValidator : AbstractValidator<ReorderBoardColumnsCommand>
{
    public ReorderBoardColumnsCommandValidator()
    {
        RuleFor(x => x.ProjectId)
            .NotEmpty();

        RuleFor(x => x.ColumnIds)
            .NotEmpty();
    }
}

public sealed class ReorderBoardColumnsCommandHandler(ApplicationDbContext dbContext, AccessGuard access, CardPlacement placement)
    : ICommandHandler<ReorderBoardColumnsCommand>
{
    public async Task ExecuteAsync(ReorderBoardColumnsCommand command, CancellationToken ct = default)
    {
        await placement.LockBoardAsync(command.ProjectId, ct);

        var (project, _, _) = await access.RequireProjectAsync(command.ProjectId, Permission.ManageBoard, ct);

        if (project.ArchivedUtc != null)
        {
            throw new DomainException(ProjectErrors.Archived);
        }

        var columns = await dbContext.BoardColumns.Where(c => c.ProjectId == project.Id).ToDictionaryAsync(c => c.Id, ct);

        // Fails when a column was added or deleted since the caller loaded the board.
        if (command.ColumnIds.Count != columns.Count || !columns.Keys.ToHashSet().SetEquals(command.ColumnIds))
        {
            throw new DomainException(BoardErrors.ColumnsChanged);
        }

        for (var i = 0; i < command.ColumnIds.Count; i++)
        {
            columns[command.ColumnIds[i]].Position = i;
        }

        await dbContext.SaveChangesAsync(ct);
    }
}
