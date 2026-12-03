using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Boards;
using Skycamp.Messaging.IntegrationTests.Infrastructure;

namespace Skycamp.Messaging.IntegrationTests;

public sealed class BoardMigrationTests(ContainersFixture containers) : DatabaseTest(containers)
{
    public override async ValueTask InitializeAsync()
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.MigrateAsync("ListingIndexes", Cancellation);
    }

    [Fact]
    public async Task Existing_projects_get_a_board_with_their_todos_in_order()
    {
        var user = await AddUserAsync("ada");
        var workspaceId = Guid.NewGuid();
        var (projectId, emptyProjectId) = (Guid.NewGuid(), Guid.NewGuid());
        await using var dbContext = CreateDbContext();

        // The model is ahead of the schema at this point.
        await dbContext.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO projectmgmt.Workspaces (Id, Name, CreateUserId, CreatedUtc, LastUpdatedUtc)
            VALUES ({workspaceId}, 'Workspace', {user.Id}, SYSUTCDATETIME(), SYSUTCDATETIME());
            INSERT INTO projectmgmt.Projects (Id, WorkspaceId, Name, IsAllAccess, CreateUserId, CreatedUtc, LastUpdatedUtc, Progress)
            VALUES ({projectId}, {workspaceId}, 'Apollo', 0, {user.Id}, SYSUTCDATETIME(), SYSUTCDATETIME(), 0),
                ({emptyProjectId}, {workspaceId}, 'Gemini', 0, {user.Id}, SYSUTCDATETIME(), SYSUTCDATETIME(), 0);
            """,
            Cancellation);

        for (var i = 0; i < 40; i++)
        {
            await dbContext.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO projectmgmt.Todos (Id, ProjectId, Text, IsCompleted, CreatedUtc, LastUpdatedUtc)
                VALUES (NEWID(), {projectId}, {$"{39 - i}"}, {i % 4 == 0}, DATEADD(minute, {39 - i}, '2026-01-01'), SYSUTCDATETIME());
                """,
                Cancellation);
        }

        await dbContext.Database.MigrateAsync(Cancellation);

        var columns = await dbContext.BoardColumns.AsNoTracking().OrderBy(c => c.Position).ToListAsync(Cancellation);
        var todos = await dbContext.Todos.AsNoTracking().ToListAsync(Cancellation);

        foreach (var id in new[] { projectId, emptyProjectId })
        {
            Assert.Equal(
                [("To do", false), ("In progress", false), ("Done", true)],
                columns.Where(c => c.ProjectId == id).Select(c => (c.Name, c.IsDone)));
        }

        Assert.All(todos, t => Assert.Equal(t.IsCompleted, columns.Single(c => c.Id == t.ColumnId).IsDone));

        foreach (var column in todos.GroupBy(t => t.ColumnId))
        {
            var cards = column.OrderBy(t => t.Rank, StringComparer.Ordinal).ToList();

            Assert.Equal(cards.Select(t => int.Parse(t.Text, null)).Order(), cards.Select(t => int.Parse(t.Text, null)));

            // The ranks are the ones that appending would have given.
            string? rank = null;
            Assert.All(cards, t => Assert.Equal(rank = Rank.Between(rank, after: null), t.Rank));
        }
    }
}
