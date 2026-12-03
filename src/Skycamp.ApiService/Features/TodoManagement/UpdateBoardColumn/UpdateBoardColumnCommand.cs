using FluentValidation;
using Skycamp.ApiService.Common.Boards;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Http;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;

namespace Skycamp.ApiService.Features.TodoManagement.UpdateBoardColumn;

public sealed record UpdateBoardColumnCommand : ICommand
{
    public required VersionPrecondition ExpectedVersion { get; init; }
    public required Guid ProjectId { get; init; }
    public required Guid ColumnId { get; init; }
    public required string Name { get; init; }
    public int? WipLimit { get; init; }
}

public sealed class UpdateBoardColumnCommandValidator : AbstractValidator<UpdateBoardColumnCommand>
{
    public UpdateBoardColumnCommandValidator()
    {
        RuleFor(x => x.ProjectId)
            .NotEmpty();

        RuleFor(x => x.ColumnId)
            .NotEmpty();

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(50);

        RuleFor(x => x.WipLimit)
            .InclusiveBetween(1, 1000);
    }
}

public sealed class UpdateBoardColumnCommandHandler(ApplicationDbContext dbContext, AccessGuard access, CardPlacement placement)
    : ICommandHandler<UpdateBoardColumnCommand>
{
    public async Task ExecuteAsync(UpdateBoardColumnCommand command, CancellationToken ct = default)
    {
        await placement.LockBoardAsync(command.ProjectId, ct);

        var (project, _, _) = await access.RequireProjectAsync(command.ProjectId, Permission.ManageBoard, ct);

        if (project.ArchivedUtc != null)
        {
            throw new DomainException(ProjectErrors.Archived);
        }

        var column = await placement.GetColumnAsync(project.Id, command.ColumnId, ct);

        command.ExpectedVersion.Require(column.RowVersion);

        if (column.IsDone && command.WipLimit is not null)
        {
            throw new DomainException(BoardErrors.DoneColumnProtected);
        }

        // A limit below the current number of cards only keeps further ones out.
        column.Name = command.Name.Trim();
        column.WipLimit = command.WipLimit;

        await dbContext.SaveChangesAsync(ct);
    }
}
