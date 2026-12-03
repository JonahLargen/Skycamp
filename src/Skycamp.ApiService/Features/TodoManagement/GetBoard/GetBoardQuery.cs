using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Caching;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;

namespace Skycamp.ApiService.Features.TodoManagement.GetBoard;

public sealed record GetBoardQuery : IQuery<GetBoardResult>, ICachedQuery<GetBoardResult>
{
    public required Guid ProjectId { get; init; }
    public int CardsPerColumn { get; init; } = 100;

    string ICachedQuery<GetBoardResult>.CacheKey => $"{ProjectId:N}:{CardsPerColumn}";

    IReadOnlyList<string> ICachedQuery<GetBoardResult>.CacheTags =>
        [CacheTags.ProjectBoard(ProjectId), CacheTags.ProjectTodos(ProjectId), CacheTags.UserProfiles];

    TimeSpan ICachedQuery<GetBoardResult>.CacheDuration => TimeSpan.FromMinutes(5);
}

public sealed class GetBoardQueryValidator : AbstractValidator<GetBoardQuery>
{
    public GetBoardQueryValidator()
    {
        RuleFor(x => x.ProjectId)
            .NotEmpty();

        RuleFor(x => x.CardsPerColumn)
            .InclusiveBetween(1, 200);
    }
}

public sealed record GetBoardResult(List<GetBoardResultColumn> Columns);

public sealed record GetBoardResultColumn
{
    public required Guid Id { get; init; }
    public required byte[] RowVersion { get; init; }
    public required string Name { get; init; }
    public required bool IsDone { get; init; }
    public int? WipLimit { get; init; }
    public required int CardCount { get; init; }
    public required List<GetBoardResultCard> Cards { get; init; }
}

public sealed record GetBoardResultCard
{
    public required Guid Id { get; init; }
    public required byte[] RowVersion { get; init; }
    public required string Text { get; init; }
    public DateOnly? DueDate { get; init; }
    public string? PrimaryAssigneeId { get; init; }
    public string? PrimaryAssigneeDisplayName { get; init; }
    public string? PrimaryAssigneeAvatarUrl { get; init; }
    public string? Notes { get; init; }
    public required bool IsCompleted { get; init; }
    public DateTime? CompletedUtc { get; init; }
}

public sealed class GetBoardQueryHandler(AccessGuard access, QueryCache cache) : IQueryHandler<GetBoardQuery, GetBoardResult>
{
    public async Task<GetBoardResult> ExecuteAsync(GetBoardQuery query, CancellationToken ct = default)
    {
        await access.RequireProjectAsync(query.ProjectId, Permission.ViewProject, ct);

        return await cache.GetAsync<GetBoardQuery, GetBoardResult>(query, ct);
    }
}

public sealed class GetBoardLoader(ApplicationDbContext dbContext) : ICachedQueryLoader<GetBoardQuery, GetBoardResult>
{
    public async Task<GetBoardResult> LoadAsync(GetBoardQuery query, CancellationToken ct)
    {
        // A single statement, so a card on its way to another column is neither missing nor in both.
        var columns = await dbContext.BoardColumns
            .Where(c => c.ProjectId == query.ProjectId)
            .OrderBy(c => c.Position)
            .Select(c => new GetBoardResultColumn
            {
                Id = c.Id,
                RowVersion = c.RowVersion,
                Name = c.Name,
                IsDone = c.IsDone,
                WipLimit = c.WipLimit,
                CardCount = dbContext.Todos.Count(t => t.ColumnId == c.Id),
                Cards = dbContext.Todos
                    .Where(t => t.ColumnId == c.Id)
                    .OrderBy(t => t.Rank)
                    .Take(query.CardsPerColumn)
                    .Select(t => new GetBoardResultCard
                    {
                        Id = t.Id,
                        RowVersion = t.RowVersion,
                        Text = t.Text,
                        DueDate = t.DueDate,
                        PrimaryAssigneeId = t.PrimaryAssigneeId,
                        PrimaryAssigneeDisplayName = t.PrimaryAssignee.DisplayName,
                        PrimaryAssigneeAvatarUrl = t.PrimaryAssignee.AvatarUrl,
                        Notes = t.Notes,
                        IsCompleted = t.IsCompleted,
                        CompletedUtc = t.CompletedUtc
                    })
                    .ToList()
            })
            .AsSingleQuery()
            .ToListAsync(ct);

        return new GetBoardResult(columns);
    }
}
