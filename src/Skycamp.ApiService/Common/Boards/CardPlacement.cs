using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;
using System.Text.Json;

namespace Skycamp.ApiService.Common.Boards;

// Finds places on a board. Callers hold the board lock from before they read anything until they commit, so two
// requests never choose the same place.
public sealed class CardPlacement(ApplicationDbContext dbContext)
{
    // The row of the done column stands for the board. Its row version is read because it is in no index, so the row
    // itself is locked whichever way it is found.
    public Task LockBoardAsync(Guid projectId, CancellationToken ct) => dbContext.Database.ExecuteSqlAsync(
        $"SELECT RowVersion FROM projectmgmt.BoardColumns WITH (UPDLOCK, ROWLOCK) WHERE ProjectId = {projectId} AND IsDone = 1", ct);

    public Task LockBoardOfTodoAsync(Guid todoId, CancellationToken ct) => dbContext.Database.ExecuteSqlAsync(
        $"""
        SELECT RowVersion FROM projectmgmt.BoardColumns WITH (UPDLOCK, ROWLOCK)
        WHERE ProjectId = (SELECT ProjectId FROM projectmgmt.Todos WHERE Id = {todoId}) AND IsDone = 1
        """,
        ct);

    public async Task<BoardColumn> GetColumnAsync(Guid projectId, Guid columnId, CancellationToken ct) =>
        await dbContext.BoardColumns.FirstOrDefaultAsync(c => c.ProjectId == projectId && c.Id == columnId, ct)
        ?? throw new DomainException(BoardErrors.ColumnNotFound);

    public Task<BoardColumn> GetFirstOpenColumnAsync(Guid projectId, CancellationToken ct) => dbContext.BoardColumns
        .Where(c => c.ProjectId == projectId && !c.IsDone)
        .OrderBy(c => c.Position)
        .FirstAsync(ct);

    public Task<BoardColumn> GetDoneColumnAsync(Guid projectId, CancellationToken ct) =>
        dbContext.BoardColumns.FirstAsync(c => c.ProjectId == projectId && c.IsDone, ct);

    public async Task RequireRoomAsync(BoardColumn column, int added, CancellationToken ct)
    {
        if (column.WipLimit is { } limit && await dbContext.Todos.CountAsync(t => t.ColumnId == column.Id, ct) + added > limit)
        {
            throw new DomainException(BoardErrors.WipLimitReached);
        }
    }

    public Task<string> RankAtEndAsync(Guid columnId, Todo? moving, CancellationToken ct) => RankAsync(
        columnId,
        moving,
        () => LastRankAsync(Others(columnId, moving), ct),
        _ => Task.FromResult<string?>(null),
        ct);

    public async Task<IReadOnlyList<string>> RanksAtEndAsync(Guid columnId, int count, CancellationToken ct)
    {
        var ranks = new List<string>(count);

        for (var isSpread = false; ranks.Count < count; isSpread = true)
        {
            if (isSpread)
            {
                ranks.Clear();
                await SpreadAsync(columnId, moving: null, ct);
            }

            var last = await LastRankAsync(Others(columnId, moving: null), ct);

            while (ranks.Count < count && (last = Rank.Between(last, after: null)) is not null)
            {
                ranks.Add(last);
            }
        }

        return ranks;
    }

    // The previous card decides. The next one serves when the previous one has left the column or there is none.
    public async Task<string> RankNextToAsync(Guid columnId, Todo moving, Guid? previousId, Guid? nextId, CancellationToken ct)
    {
        if (previousId is null && nextId is null)
        {
            return await RankAtEndAsync(columnId, moving, ct);
        }

        var cards = Others(columnId, moving);

        if (await cards.AnyAsync(t => t.Id == previousId, ct))
        {
            return await RankAsync(
                columnId,
                moving,
                () => RankOfAsync(previousId, ct),
                rank => FirstRankAsync(cards.Where(t => t.Rank.CompareTo(rank) > 0), ct),
                ct);
        }

        if (!await cards.AnyAsync(t => t.Id == nextId, ct))
        {
            throw new DomainException(BoardErrors.NeighborMoved);
        }

        return await RankAsync(
            columnId,
            moving,
            async () =>
            {
                var rank = await RankOfAsync(nextId, ct);

                return await LastRankAsync(cards.Where(t => t.Rank.CompareTo(rank) < 0), ct);
            },
            _ => RankOfAsync(nextId, ct),
            ct);
    }

    private async Task<string> RankAsync(
        Guid columnId, Todo? moving, Func<Task<string?>> findBefore, Func<string?, Task<string?>> findAfter, CancellationToken ct)
    {
        for (var isSpread = false; ; isSpread = true)
        {
            var before = await findBefore();

            if (Rank.Between(before, await findAfter(before)) is { } rank)
            {
                return rank;
            }

            if (isSpread)
            {
                throw new InvalidOperationException($"Column {columnId} has no room for another card.");
            }

            await SpreadAsync(columnId, moving, ct);
        }
    }

    // One statement, so that the unique index only sees the result. The moving card is left alone, because its row
    // version was already compared with the caller's. The save that follows invalidates the cached board.
    private async Task SpreadAsync(Guid columnId, Todo? moving, CancellationToken ct)
    {
        var ids = await Others(columnId, moving).OrderBy(t => t.Rank).Select(t => t.Id).ToListAsync(ct);
        var ranks = JsonSerializer.Serialize(ids.Zip(Rank.Spread(ids.Count, moving?.Rank), (id, rank) => new { id, rank }));

        await dbContext.Database.ExecuteSqlAsync(
            $"""
            UPDATE t SET Rank = r.rank
            FROM projectmgmt.Todos t
            JOIN OPENJSON({ranks}) WITH (id uniqueidentifier, rank varchar(40) COLLATE Latin1_General_100_BIN2) r ON r.id = t.Id
            """,
            ct);
    }

    private IQueryable<Todo> Others(Guid columnId, Todo? moving)
    {
        var movingId = moving?.Id ?? Guid.Empty;

        return dbContext.Todos.Where(t => t.ColumnId == columnId && t.Id != movingId);
    }

    private Task<string?> RankOfAsync(Guid? todoId, CancellationToken ct) =>
        dbContext.Todos.Where(t => t.Id == todoId).Select(t => t.Rank).FirstOrDefaultAsync(ct);

    private static Task<string?> FirstRankAsync(IQueryable<Todo> cards, CancellationToken ct) =>
        cards.OrderBy(t => t.Rank).Select(t => t.Rank).FirstOrDefaultAsync(ct);

    private static Task<string?> LastRankAsync(IQueryable<Todo> cards, CancellationToken ct) =>
        cards.OrderByDescending(t => t.Rank).Select(t => t.Rank).FirstOrDefaultAsync(ct);
}
