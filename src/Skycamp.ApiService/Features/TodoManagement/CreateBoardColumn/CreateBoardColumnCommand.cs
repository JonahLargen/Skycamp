using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Boards;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Features.TodoManagement.CreateBoardColumn;

public sealed record CreateBoardColumnCommand : ICommand<CreateBoardColumnResult>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; }
    public required Guid ProjectId { get; init; }
    public required string Name { get; init; }
    public int? WipLimit { get; init; }
}

public sealed class CreateBoardColumnCommandValidator : AbstractValidator<CreateBoardColumnCommand>
{
    public CreateBoardColumnCommandValidator()
    {
        RuleFor(x => x.ProjectId)
            .NotEmpty();

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(50);

        RuleFor(x => x.WipLimit)
            .InclusiveBetween(1, 1000);
    }
}

public sealed record CreateBoardColumnResult(Guid Id);

public sealed class CreateBoardColumnCommandHandler(ApplicationDbContext dbContext, AccessGuard access, CardPlacement placement)
    : ICommandHandler<CreateBoardColumnCommand, CreateBoardColumnResult>
{
    public async Task<CreateBoardColumnResult> ExecuteAsync(CreateBoardColumnCommand command, CancellationToken ct = default)
    {
        await placement.LockBoardAsync(command.ProjectId, ct);

        var (project, _, _) = await access.RequireProjectAsync(command.ProjectId, Permission.ManageBoard, ct);

        if (project.ArchivedUtc != null)
        {
            throw new DomainException(ProjectErrors.Archived);
        }

        var columns = await dbContext.BoardColumns.Where(c => c.ProjectId == project.Id).OrderBy(c => c.Position).ToListAsync(ct);

        if (columns.Count >= BoardColumn.MaxPerProject)
        {
            throw new DomainException(BoardErrors.TooManyColumns);
        }

        var column = new BoardColumn { ProjectId = project.Id, Name = command.Name.Trim(), WipLimit = command.WipLimit };

        // Ahead of the done column when that is last, which is where new columns are expected.
        columns.Insert(columns[^1].IsDone ? columns.Count - 1 : columns.Count, column);

        for (var i = 0; i < columns.Count; i++)
        {
            columns[i].Position = i;
        }

        dbContext.BoardColumns.Add(column);

        await dbContext.SaveChangesAsync(ct);

        return new CreateBoardColumnResult(column.Id);
    }
}
