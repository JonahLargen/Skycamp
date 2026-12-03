using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Boards;
using Skycamp.ApiService.Data.ProjectManagement;
using Skycamp.ApiService.IntegrationTests.Infrastructure;
using Skycamp.Contracts.Events;
using Skycamp.Contracts.Serialization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Skycamp.ApiService.IntegrationTests;

public sealed class BoardTests(ApiFixture fixture) : ApiTest(fixture)
{
    private string BoardUrl => $"/todomanagement/projects/{World.ProjectId}/board";

    [Fact]
    public async Task New_project_starts_with_the_default_columns()
    {
        var created = await SendAsync(Actor.Member, HttpMethod.Post, $"{WorkspaceUrl}/projects", new { name = "Summit push" });
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();

        var columns = await GetColumnsAsync($"/todomanagement/projects/{id}/board", Actor.Member);

        Assert.Equal([("To do", false), ("In progress", false), ("Done", true)], columns.Select(c => (c.Name, c.IsDone)));
    }

    [Fact]
    public async Task New_todo_goes_to_the_end_of_the_first_column_or_the_named_one()
    {
        var first = await CreateAsync("first");
        var second = await CreateAsync("second");
        var named = await CreateAsync("named", World.OtherColumnId);

        Assert.Equal([World.TodoId, first, second], await GetCardsAsync(World.ColumnId));
        Assert.Equal([named], await GetCardsAsync(World.OtherColumnId));
    }

    [Fact]
    public async Task New_todo_cannot_start_in_the_done_column_or_in_another_project()
    {
        var foreignColumn = await ScalarAsync(db => db.BoardColumns.Where(c => c.ProjectId == World.ForeignProjectId).Select(c => c.Id).FirstAsync(Ct));

        var done = await SendAsync(Actor.Member, HttpMethod.Post, ProjectTodosUrl, new { text = "x", columnId = World.DoneColumnId });
        var foreign = await SendAsync(Actor.Member, HttpMethod.Post, ProjectTodosUrl, new { text = "x", columnId = foreignColumn });

        await AssertStatusAsync(HttpStatusCode.BadRequest, done);
        await AssertProblemAsync(done, "board-open-column-required");
        await AssertStatusAsync(HttpStatusCode.NotFound, foreign);
        await AssertProblemAsync(foreign, "board-column-not-found");
    }

    [Fact]
    public async Task Card_goes_after_the_previous_or_before_the_next_one()
    {
        var (a, b, c) = (World.TodoId, await CreateAsync("b"), await CreateAsync("c"));

        await MoveOkAsync(c, World.ColumnId, next: a);
        Assert.Equal([c, a, b], await GetCardsAsync(World.ColumnId));

        await MoveOkAsync(c, World.ColumnId, previous: a, next: b);
        Assert.Equal([a, c, b], await GetCardsAsync(World.ColumnId));

        await MoveOkAsync(a, World.ColumnId);
        Assert.Equal([c, b, a], await GetCardsAsync(World.ColumnId));

        await MoveOkAsync(b, World.OtherColumnId);
        Assert.Equal([c, a], await GetCardsAsync(World.ColumnId));
        Assert.Equal([b], await GetCardsAsync(World.OtherColumnId));
    }

    [Fact]
    public async Task Next_card_decides_when_the_previous_one_has_left()
    {
        var (a, b, c) = (World.TodoId, await CreateAsync("b"), await CreateAsync("c"));
        await MoveOkAsync(a, World.DoneColumnId);

        await MoveOkAsync(c, World.ColumnId, previous: a, next: b);
        Assert.Equal([c, b], await GetCardsAsync(World.ColumnId));

        var before = await GetDatabaseStateAsync();
        var response = await MoveAsync(c, World.ColumnId, previous: a);
        await AssertStatusAsync(HttpStatusCode.Conflict, response);
        await AssertProblemAsync(response, "board-neighbor-moved");
        Assert.Equal(before, await GetDatabaseStateAsync());
    }

    [Fact]
    public async Task Column_of_another_project_is_not_found()
    {
        var foreignColumn = await ScalarAsync(db => db.BoardColumns.Where(c => c.ProjectId == World.ForeignProjectId).Select(c => c.Id).FirstAsync(Ct));
        var before = await GetDatabaseStateAsync();

        foreach (var columnId in new[] { foreignColumn, Guid.NewGuid() })
        {
            await AssertStatusAsync(HttpStatusCode.NotFound, await MoveAsync(World.TodoId, columnId));
            await AssertStatusAsync(HttpStatusCode.NotFound, await SendAsync(Actor.Owner, HttpMethod.Put, ColumnUrl(columnId), new { name = "x" }));
            await AssertStatusAsync(HttpStatusCode.NotFound, await DeleteColumnAsync(columnId, World.OtherColumnId));
            await AssertStatusAsync(HttpStatusCode.NotFound, await DeleteColumnAsync(World.ColumnId, columnId));
        }

        Assert.Equal(before, await GetDatabaseStateAsync());
    }

    [Fact]
    public async Task Done_column_completes_and_leaving_it_reopens()
    {
        await MoveOkAsync(World.TodoId, World.DoneColumnId);
        Assert.True((await GetTodoAsync()).IsCompleted);
        Assert.NotNull((await GetTodoAsync()).CompletedUtc);
        Assert.Equal(["todo.completed.v1", "todo.moved.v1"], (await GetOutboxAsync()).Select(m => m.Type).Order());

        await ExecuteSqlAsync("DELETE FROM messaging.OutboxMessages");
        await MoveOkAsync(World.TodoId, World.OtherColumnId);

        Assert.False((await GetTodoAsync()).IsCompleted);
        Assert.Null((await GetTodoAsync()).CompletedUtc);
        Assert.Equal(["todo.moved.v1", "todo.uncompleted.v1"], (await GetOutboxAsync()).Select(m => m.Type).Order());
    }

    [Fact]
    public async Task Toggling_moves_between_the_done_and_the_first_open_column()
    {
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Member, HttpMethod.Post, $"{TodoUrl}/toggle-complete"));
        Assert.Equal([World.TodoId], await GetCardsAsync(World.DoneColumnId));

        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Member, HttpMethod.Post, $"{TodoUrl}/toggle-complete"));
        Assert.Equal([World.TodoId], await GetCardsAsync(World.ColumnId));
    }

    [Fact]
    public async Task Move_emits_an_event_with_both_columns()
    {
        await MoveOkAsync(World.TodoId, World.OtherColumnId);

        var message = Assert.Single(await GetOutboxAsync());
        var moved = Assert.IsType<TodoMovedEventV1>(IntegrationEventSerializer.Deserialize(message.Type, Encoding.UTF8.GetBytes(message.Payload)));

        Assert.Equal((World.TodoId, World.TodoText), (moved.TodoId, moved.Text));
        Assert.Equal((World.ColumnId, "To do"), (moved.FromColumnId, moved.FromColumnName));
        Assert.Equal((World.OtherColumnId, "In progress"), (moved.ToColumnId, moved.ToColumnName));
        Assert.False(moved.ChangedCompletion);
        Assert.Equal((World.ProjectId, World.UserId(Actor.Member)), (moved.ProjectId, moved.ActorUserId));
    }

    [Fact]
    public async Task Version_of_a_move_can_be_used_for_the_next()
    {
        var response = await MoveOkAsync(World.TodoId, World.OtherColumnId);
        var version = response.GetProperty("version").GetString();

        await AssertStatusAsync(HttpStatusCode.OK, await MoveAsync(World.TodoId, World.ColumnId, ifMatch: $"\"{version}\""));
        await AssertStatusAsync(HttpStatusCode.PreconditionFailed, await MoveAsync(World.TodoId, World.ColumnId, ifMatch: $"\"{version}\""));
    }

    [Fact]
    public async Task Concurrent_moves_of_one_card_let_one_win()
    {
        var version = (await GetColumnsAsync())[0].Cards.Single().Version;

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(i =>
            MoveAsync(World.TodoId, i % 2 == 0 ? World.OtherColumnId : World.DoneColumnId, ifMatch: $"\"{version}\"")));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(5, responses.Count(r => r.StatusCode == HttpStatusCode.PreconditionFailed));
        Assert.Single((await GetColumnsAsync()).SelectMany(c => c.Cards));
    }

    [Fact]
    public async Task Concurrent_moves_lose_and_duplicate_nothing()
    {
        var ids = new List<Guid> { World.TodoId };

        for (var i = 0; i < 11; i++)
        {
            ids.Add(await CreateAsync($"card {i}"));
        }

        var responses = await Task.WhenAll(ids.SelectMany((id, i) => new[]
        {
            MoveAsync(id, World.OtherColumnId, next: i == 0 ? null : ids[0]),
            MoveAsync(id, World.ColumnId),
            MoveAsync(id, World.DoneColumnId),
            MoveAsync(id, World.OtherColumnId)
        }));

        Assert.All(responses, r => Assert.True(r.StatusCode is HttpStatusCode.OK or HttpStatusCode.Conflict, $"{r.StatusCode}"));
        Assert.Contains(responses, r => r.StatusCode == HttpStatusCode.OK);

        var columns = await GetColumnsAsync();
        Assert.Equal(ids.Order(), columns.SelectMany(c => c.Cards).Select(c => c.Id).Order());
        Assert.All(columns, c => Assert.All(c.Cards, card => Assert.Equal(c.IsDone, card.IsCompleted)));
        Assert.All(columns, c => Assert.Equal(c.Cards.Count, c.CardCount));
    }

    // All of them choose the same gap at the same time.
    [Fact]
    public async Task Concurrent_inserts_into_one_gap_all_fit()
    {
        var last = await CreateAsync("last");
        var ids = new List<Guid>();

        for (var i = 0; i < 12; i++)
        {
            ids.Add(await CreateAsync($"card {i}", World.OtherColumnId));
        }

        var responses = await Task.WhenAll(ids.Select(id => MoveAsync(id, World.ColumnId, previous: World.TodoId)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var cards = await GetCardsAsync(World.ColumnId);
        Assert.Equal(World.TodoId, cards[0]);
        Assert.Equal(last, cards[^1]);
        Assert.Equal(ids.Order(), cards[1..^1].Order());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Cards_are_spread_out_when_a_gap_is_used_up(bool isWithinColumn)
    {
        var (a, b) = (World.TodoId, await CreateAsync("b"));
        var moving = await CreateAsync("moving", isWithinColumn ? World.ColumnId : World.OtherColumnId);
        var prefix = new string('8', Rank.MaxLength - 1);
        await ExecuteSqlAsync($"""
            UPDATE projectmgmt.Todos SET Rank = '{prefix}1' WHERE Id = '{a}';
            UPDATE projectmgmt.Todos SET Rank = '{prefix}2' WHERE Id = '{b}';
            UPDATE projectmgmt.Todos SET Rank = '80000000' WHERE Id = '{moving}';
            """);
        var version = (await GetColumnsAsync()).SelectMany(c => c.Cards).Single(c => c.Id == moving).Version;

        await AssertStatusAsync(HttpStatusCode.OK, await MoveAsync(moving, World.ColumnId, previous: a, next: b, ifMatch: $"\"{version}\""));

        Assert.Equal([a, moving, b], await GetCardsAsync(World.ColumnId));
        Assert.All(await ScalarAsync(db => db.Todos.Where(t => t.ColumnId == World.ColumnId).Select(t => t.Rank).ToListAsync(Ct)), r => Assert.Equal(8, r.Length));
    }

    [Theory]
    [InlineData("FFFFFFFF", true)]
    [InlineData("00000001", false)]
    public async Task Cards_are_spread_out_when_the_range_is_used_up(string rank, bool atEnd)
    {
        await ExecuteSqlAsync($"UPDATE projectmgmt.Todos SET Rank = '{rank}' WHERE Id = '{World.TodoId}'");
        var other = await CreateAsync("other", World.OtherColumnId);

        await MoveOkAsync(other, World.ColumnId, next: atEnd ? null : World.TodoId);

        Assert.Equal(atEnd ? [World.TodoId, other] : [other, World.TodoId], await GetCardsAsync(World.ColumnId));
    }

    [Fact]
    public async Task Full_column_takes_no_more_cards_but_can_be_reordered()
    {
        var second = await CreateAsync("second");
        await SetLimitAsync(World.ColumnId, 2);
        var outside = await CreateAsync("outside", World.OtherColumnId);

        await AssertFullAsync(await MoveAsync(outside, World.ColumnId));
        await AssertFullAsync(await SendAsync(Actor.Member, HttpMethod.Post, ProjectTodosUrl, new { text = "third" }));
        await MoveOkAsync(second, World.ColumnId, next: World.TodoId);

        await MoveOkAsync(second, World.DoneColumnId);
        await MoveOkAsync(outside, World.ColumnId);
        await AssertFullAsync(await SendAsync(Actor.Member, HttpMethod.Post, $"/todomanagement/todos/{second}/toggle-complete"));
    }

    [Fact]
    public async Task Concurrent_moves_do_not_exceed_the_limit()
    {
        await SetLimitAsync(World.OtherColumnId, 3);
        var ids = new List<Guid> { World.TodoId };

        for (var i = 0; i < 7; i++)
        {
            ids.Add(await CreateAsync($"card {i}"));
        }

        var responses = await Task.WhenAll(ids.Select(id => MoveAsync(id, World.OtherColumnId)));

        Assert.Equal(3, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(5, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(3, (await GetCardsAsync(World.OtherColumnId)).Count);
    }

    [Fact]
    public async Task New_column_comes_before_a_trailing_done_column()
    {
        var id = await CreateColumnAsync("Review");
        Assert.Equal([World.ColumnId, World.OtherColumnId, id, World.DoneColumnId], (await GetColumnsAsync()).Select(c => c.Id));

        await ReorderAsync(HttpStatusCode.OK, World.DoneColumnId, id, World.ColumnId, World.OtherColumnId);
        var last = await CreateColumnAsync("Later");
        Assert.Equal([World.DoneColumnId, id, World.ColumnId, World.OtherColumnId, last], (await GetColumnsAsync()).Select(c => c.Id));
    }

    [Fact]
    public async Task Board_has_a_limit_of_columns()
    {
        for (var i = 3; i < BoardColumn.MaxPerProject; i++)
        {
            await CreateColumnAsync($"Column {i}");
        }

        var response = await SendAsync(Actor.Owner, HttpMethod.Post, $"{BoardUrl}/columns", new { name = "One more" });

        await AssertStatusAsync(HttpStatusCode.Conflict, response);
        await AssertProblemAsync(response, "board-too-many-columns");
    }

    [Fact]
    public async Task Order_must_name_every_column_once()
    {
        await ReorderAsync(HttpStatusCode.Conflict, World.ColumnId, World.DoneColumnId);
        await ReorderAsync(HttpStatusCode.Conflict, World.ColumnId, World.ColumnId, World.DoneColumnId);
        await ReorderAsync(HttpStatusCode.Conflict, World.ColumnId, World.OtherColumnId, Guid.NewGuid());
        await ReorderAsync(HttpStatusCode.Conflict, World.ColumnId, World.OtherColumnId, World.DoneColumnId, World.DoneColumnId);
        Assert.Equal([World.ColumnId, World.OtherColumnId, World.DoneColumnId], (await GetColumnsAsync()).Select(c => c.Id));
    }

    [Fact]
    public async Task Done_column_can_be_renamed_but_not_limited_or_deleted()
    {
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Owner, HttpMethod.Put, ColumnUrl(World.DoneColumnId), new { name = " Shipped " }));
        Assert.Equal("Shipped", (await GetColumnsAsync())[^1].Name);

        foreach (var response in new[]
        {
            await SendAsync(Actor.Owner, HttpMethod.Put, ColumnUrl(World.DoneColumnId), new { name = "Shipped", wipLimit = 3 }),
            await DeleteColumnAsync(World.DoneColumnId, World.ColumnId)
        })
        {
            await AssertStatusAsync(HttpStatusCode.Conflict, response);
            await AssertProblemAsync(response, "board-done-column-protected");
        }
    }

    [Fact]
    public async Task Cards_of_a_deleted_column_go_to_the_end_of_the_target_in_order()
    {
        var b = await CreateAsync("b");
        var existing = await CreateAsync("existing", World.OtherColumnId);
        await ExecuteSqlAsync("DELETE FROM messaging.OutboxMessages");

        await AssertStatusAsync(HttpStatusCode.OK, await DeleteColumnAsync(World.ColumnId, World.OtherColumnId));

        Assert.Equal([World.OtherColumnId, World.DoneColumnId], (await GetColumnsAsync()).Select(c => c.Id));
        Assert.Equal([existing, World.TodoId, b], await GetCardsAsync(World.OtherColumnId));
        Assert.Equal(["todo.moved.v1", "todo.moved.v1"], (await GetOutboxAsync()).Select(m => m.Type));
    }

    [Fact]
    public async Task Target_of_a_deleted_column_must_be_another_open_one_with_room()
    {
        await SetLimitAsync(World.OtherColumnId, 1);
        await CreateAsync("second");
        var before = await GetDatabaseStateAsync();

        var same = await DeleteColumnAsync(World.ColumnId, World.ColumnId);
        var done = await DeleteColumnAsync(World.ColumnId, World.DoneColumnId);
        var full = await DeleteColumnAsync(World.ColumnId, World.OtherColumnId);

        await AssertStatusAsync(HttpStatusCode.BadRequest, same);
        await AssertProblemAsync(same, "board-other-column-required");
        await AssertStatusAsync(HttpStatusCode.BadRequest, done);
        await AssertProblemAsync(done, "board-open-column-required");
        await AssertFullAsync(full);
        Assert.Equal(before, await GetDatabaseStateAsync());
    }

    [Fact]
    public async Task Deleting_a_column_while_cards_move_into_it_loses_none()
    {
        var ids = new List<Guid> { World.TodoId };

        for (var i = 0; i < 7; i++)
        {
            ids.Add(await CreateAsync($"card {i}"));
        }

        var review = await CreateColumnAsync("Review");
        var moves = ids.Select(id => MoveAsync(id, review)).ToList();
        var deletion = DeleteColumnAsync(review, World.OtherColumnId);
        var responses = await Task.WhenAll(moves);

        await AssertStatusAsync(HttpStatusCode.OK, await deletion);
        Assert.All(responses, r => Assert.True(r.StatusCode is HttpStatusCode.OK or HttpStatusCode.NotFound, $"{r.StatusCode}"));
        Assert.Equal(ids.Order(), (await GetColumnsAsync()).SelectMany(c => c.Cards).Select(c => c.Id).Order());
    }

    [Fact]
    public async Task Board_shows_the_first_cards_and_counts_all()
    {
        await CreateAsync("second");
        await CreateAsync("third");

        var column = (await GetColumnsAsync($"{BoardUrl}?cardsPerColumn=2"))[0];

        Assert.Equal(3, column.CardCount);
        Assert.Equal(2, column.Cards.Count);
        await AssertStatusAsync(HttpStatusCode.BadRequest, await SendAsync(Actor.Viewer, HttpMethod.Get, $"{BoardUrl}?cardsPerColumn=201"));
    }

    // The board is read in between, so a missed invalidation shows the old state.
    [Fact]
    public async Task Cached_board_follows_every_change()
    {
        Assert.Equal("To do", (await GetColumnsAsync())[0].Name);

        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Owner, HttpMethod.Put, ColumnUrl(World.ColumnId), new { name = "Backlog", wipLimit = 4 }));
        Assert.Equal(("Backlog", 4), ((await GetColumnsAsync())[0].Name, (await GetColumnsAsync())[0].WipLimit));

        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Owner, HttpMethod.Put, TodoUrl, new { text = "Renamed" }));
        Assert.Equal("Renamed", (await GetColumnsAsync())[0].Cards.Single().Text);

        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Owner, HttpMethod.Delete, TodoUrl));
        Assert.Empty((await GetColumnsAsync())[0].Cards);
    }

    [Fact]
    public async Task Todo_cannot_be_stored_in_a_column_of_another_project()
    {
        await using var db = Fixture.CreateDbContext();
        var foreignColumn = await db.BoardColumns.Where(c => c.ProjectId == World.ForeignProjectId).Select(c => c.Id).FirstAsync(Ct);

        await Assert.ThrowsAnyAsync<Exception>(() => db.Todos.ExecuteUpdateAsync(s => s.SetProperty(t => t.ColumnId, foreignColumn), Ct));
    }

    private string ColumnUrl(Guid id) => $"{BoardUrl}/columns/{id}";

    private async Task<Guid> CreateAsync(string text, Guid? columnId = null)
    {
        var response = await SendAsync(Actor.Member, HttpMethod.Post, ProjectTodosUrl, new { text, columnId });
        await AssertStatusAsync(HttpStatusCode.OK, response);

        return (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();
    }

    private async Task<Guid> CreateColumnAsync(string name)
    {
        var response = await SendAsync(Actor.Owner, HttpMethod.Post, $"{BoardUrl}/columns", new { name });
        await AssertStatusAsync(HttpStatusCode.OK, response);

        return (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();
    }

    private Task<HttpResponseMessage> MoveAsync(Guid id, Guid column, Guid? previous = null, Guid? next = null, string ifMatch = "*") => SendAsync(
        Actor.Member,
        HttpMethod.Post,
        $"/todomanagement/todos/{id}/move",
        new { columnId = column, previousTodoId = previous, nextTodoId = next },
        ("If-Match", ifMatch));

    private async Task<JsonElement> MoveOkAsync(Guid id, Guid column, Guid? previous = null, Guid? next = null)
    {
        var response = await MoveAsync(id, column, previous, next);
        await AssertStatusAsync(HttpStatusCode.OK, response);

        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private Task<HttpResponseMessage> DeleteColumnAsync(Guid id, Guid target) =>
        SendAsync(Actor.Owner, HttpMethod.Delete, $"{ColumnUrl(id)}?targetColumnId={target}");

    private async Task ReorderAsync(HttpStatusCode expected, params Guid[] columnIds) =>
        await AssertStatusAsync(expected, await SendAsync(Actor.Owner, HttpMethod.Put, $"{BoardUrl}/column-order", new { columnIds }));

    private async Task SetLimitAsync(Guid columnId, int limit) =>
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Owner, HttpMethod.Put, ColumnUrl(columnId), new { name = "Limited", wipLimit = limit }));

    private static async Task AssertFullAsync(HttpResponseMessage response)
    {
        await AssertStatusAsync(HttpStatusCode.Conflict, response);
        await AssertProblemAsync(response, "board-wip-limit-reached");
    }

    private async Task<List<Column>> GetColumnsAsync(string? path = null, Actor actor = Actor.Viewer) =>
        (await GetJsonAsync(actor, path ?? BoardUrl)).GetProperty("columns").Deserialize<List<Column>>(JsonSerializerOptions.Web)!;

    private async Task<List<Guid>> GetCardsAsync(Guid columnId) =>
        [.. (await GetColumnsAsync()).Single(c => c.Id == columnId).Cards.Select(c => c.Id)];

    private Task<Todo> GetTodoAsync() => ScalarAsync(db => db.Todos.SingleAsync(t => t.Id == World.TodoId, Ct));

    private async Task<T> ScalarAsync<T>(Func<Data.ApplicationDbContext, Task<T>> read)
    {
        await using var db = Fixture.CreateDbContext();

        return await read(db);
    }

    private sealed record Column(Guid Id, string Version, string Name, bool IsDone, int? WipLimit, int CardCount, List<Card> Cards);

    private sealed record Card(Guid Id, string Version, string Text, bool IsCompleted);
}
