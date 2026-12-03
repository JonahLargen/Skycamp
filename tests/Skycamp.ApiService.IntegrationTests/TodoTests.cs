using Skycamp.ApiService.IntegrationTests.Infrastructure;
using System.Net;
using System.Text.Json;

namespace Skycamp.ApiService.IntegrationTests;

public sealed class TodoTests(ApiFixture fixture) : ApiTest(fixture)
{
    [Fact]
    public async Task Created_todo_is_listed()
    {
        var response = await SendAsync(Actor.Member, HttpMethod.Post, ProjectTodosUrl, new
        {
            text = " Boil water ",
            dueDate = "2030-07-01",
            primaryAssigneeId = World.UserId(Actor.Viewer)
        });
        await AssertStatusAsync(HttpStatusCode.OK, response);

        var todo = Assert.Single(await GetTodosAsync(), t => t.GetProperty("text").GetString() == "Boil water");

        Assert.Equal("2030-07-01", todo.GetProperty("dueDate").GetString());
        Assert.Equal(World.UserId(Actor.Viewer), todo.GetProperty("primaryAssigneeId").GetString());
        Assert.Equal(World.UserId(Actor.Member), todo.GetProperty("createUserId").GetString());
        Assert.False(todo.GetProperty("isCompleted").GetBoolean());
    }

    [Fact]
    public async Task List_contains_only_the_projects_todos()
    {
        var todo = Assert.Single(await GetTodosAsync());

        Assert.Equal(World.TodoId, todo.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Update_replaces_every_field()
    {
        var response = await SendAsync(Actor.Member, HttpMethod.Put, TodoUrl, new
        {
            text = "Boil water",
            primaryAssigneeId = World.UserId(Actor.Admin),
            notes = " Use the stream "
        });
        await AssertStatusAsync(HttpStatusCode.OK, response);

        var todo = Assert.Single(await GetTodosAsync());

        Assert.Equal("Boil water", todo.GetProperty("text").GetString());
        Assert.Equal(JsonValueKind.Null, todo.GetProperty("dueDate").ValueKind);
        Assert.Equal(World.UserId(Actor.Admin), todo.GetProperty("primaryAssigneeId").GetString());
        Assert.Equal("Use the stream", todo.GetProperty("notes").GetString());
    }

    [Fact]
    public async Task Toggle_sets_and_clears_completion()
    {
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Member, HttpMethod.Post, $"{TodoUrl}/toggle-complete"));

        var todo = Assert.Single(await GetTodosAsync());
        Assert.True(todo.GetProperty("isCompleted").GetBoolean());
        Assert.NotEqual(JsonValueKind.Null, todo.GetProperty("completedUtc").ValueKind);

        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Member, HttpMethod.Post, $"{TodoUrl}/toggle-complete"));

        todo = Assert.Single(await GetTodosAsync());
        Assert.False(todo.GetProperty("isCompleted").GetBoolean());
        Assert.Equal(JsonValueKind.Null, todo.GetProperty("completedUtc").ValueKind);
    }

    [Fact]
    public async Task Deleted_todo_is_gone()
    {
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Member, HttpMethod.Delete, TodoUrl));

        Assert.Empty(await GetTodosAsync());
        await AssertStatusAsync(HttpStatusCode.NotFound, await SendAsync(Actor.Member, HttpMethod.Delete, TodoUrl));
    }

    // Colleague owns the workspace, but only the project role counts.
    [Fact]
    public async Task Project_viewer_who_owns_the_workspace_can_read_but_not_write()
    {
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Colleague, HttpMethod.Post, $"{ProjectUrl}/join", new { }));

        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Colleague, HttpMethod.Get, ProjectTodosUrl));
        await AssertStatusAsync(HttpStatusCode.Forbidden, await SendAsync(Actor.Colleague, HttpMethod.Post, ProjectTodosUrl, new { text = "Boil water" }));
        await AssertStatusAsync(HttpStatusCode.Forbidden, await SendAsync(Actor.Colleague, HttpMethod.Delete, TodoUrl));
    }

    [Theory]
    [InlineData("user-Colleague")]
    [InlineData("user-Outsider")]
    [InlineData("nobody")]
    public async Task Assignee_must_be_a_project_member(string assignee)
    {
        var before = await GetDatabaseStateAsync();
        var body = new { text = "Boil water", primaryAssigneeId = assignee };

        await AssertStatusAsync(HttpStatusCode.BadRequest, await SendAsync(Actor.Member, HttpMethod.Post, ProjectTodosUrl, body));
        await AssertStatusAsync(HttpStatusCode.BadRequest, await SendAsync(Actor.Member, HttpMethod.Put, TodoUrl, body));

        Assert.Equal(before, await GetDatabaseStateAsync());
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task Todo_can_be_unassigned(string? assignee)
    {
        var body = new { text = "Boil water", primaryAssigneeId = assignee };

        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Member, HttpMethod.Post, ProjectTodosUrl, body));
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Member, HttpMethod.Put, TodoUrl, body));

        Assert.All(await GetTodosAsync(), t => Assert.Equal(JsonValueKind.Null, t.GetProperty("primaryAssigneeId").ValueKind));
    }

    [Fact]
    public async Task Todo_of_a_departed_assignee_stays_editable()
    {
        var assignee = World.UserId(Actor.Member);
        var body = new { text = "Boil water", primaryAssigneeId = assignee };

        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Owner, HttpMethod.Put, TodoUrl, body));
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Owner, HttpMethod.Delete, $"{ProjectUrl}/users/{assignee}"));

        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Owner, HttpMethod.Put, TodoUrl, body with { text = "Boil more water" }));
        await AssertStatusAsync(HttpStatusCode.BadRequest, await SendAsync(Actor.Owner, HttpMethod.Post, ProjectTodosUrl, body));
    }

    [Theory]
    [InlineData("UpdateTodoV1")]
    [InlineData("ToggleTodoCompleteV1")]
    [InlineData("MoveTodoV1")]
    [InlineData("DeleteTodoV1")]
    public async Task Concurrent_change_is_a_conflict_and_emits_nothing(string endpointName)
    {
        var endpoint = EndpointCatalog.All[endpointName];
        Fixture.Factory.Interference.BeforeNextSave("UPDATE projectmgmt.Todos SET Notes = 'Written by someone else'");

        var response = await SendAsync(Actor.Member, endpoint.Method, endpoint.Path(World.Own), endpoint.Body?.Invoke(World.Own));

        await AssertStatusAsync(HttpStatusCode.Conflict, response);
        Assert.Equal("Written by someone else", Assert.Single(await GetTodosAsync()).GetProperty("notes").GetString());
        Assert.Empty(await GetOutboxAsync());
    }

    private async Task<List<JsonElement>> GetTodosAsync() =>
        [.. (await GetJsonAsync(Actor.Viewer, ProjectTodosUrl)).GetProperty("todos").EnumerateArray()];
}
