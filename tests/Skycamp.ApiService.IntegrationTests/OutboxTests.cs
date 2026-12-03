using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.IntegrationTests.Infrastructure;
using Skycamp.Contracts.Events;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Skycamp.ApiService.IntegrationTests;

public sealed class OutboxTests(ApiFixture fixture) : ApiTest(fixture)
{
    public static TheoryData<string, string> EmittingRequests() => new()
    {
        { "CreateProjectV1", """{ "name": "New project" }""" },
        { "CreateTodoV1", """{ "text": "Boil water" }""" },
        { "UpdateTodoV1", """{ "text": "Boil water", "dueDate": "2030-07-01" }""" },
        { "ToggleTodoCompleteV1", "null" },
        { "DeleteTodoV1", "null" }
    };

    [Fact]
    public async Task Creating_a_project_emits_project_created()
    {
        var id = await PostForIdAsync($"{WorkspaceUrl}/projects", new { name = " Summit push ", description = "Top", isAllAccess = true });

        var created = await SingleEventAsync<ProjectCreatedEventV1>();

        Assert.Equal(id, created.Id);
        Assert.Equal(World.WorkspaceId, created.WorkspaceId);
        Assert.Equal("Summit push", created.Name);
        Assert.Equal("Top", created.Description);
        Assert.True(created.IsAllAccess);
        Assert.Equal(World.UserId(Actor.Member), created.CreateUserId);
        Assert.Equal("The Member", created.CreateUserDisplayName);
    }

    [Fact]
    public async Task Creating_a_todo_emits_todo_created()
    {
        var id = await PostForIdAsync(ProjectTodosUrl, new
        {
            text = " Boil water ",
            dueDate = "2030-07-01",
            primaryAssigneeId = World.UserId(Actor.Viewer),
            notes = " Use the stream "
        });

        var created = await SingleEventAsync<TodoCreatedEventV1>();

        Assert.Equal(id, created.Id);
        Assert.Equal(World.ProjectId, created.ProjectId);
        Assert.Equal(World.ProjectName, created.ProjectName);
        Assert.Equal("Boil water", created.Text);
        Assert.Equal(new DateOnly(2030, 7, 1), created.DueDate);
        Assert.Equal(World.UserId(Actor.Viewer), created.PrimaryAssigneeId);
        Assert.Equal("The Viewer", created.PrimaryAssigneeDisplayName);
        Assert.Equal("Use the stream", created.Notes);
        Assert.Equal(World.UserId(Actor.Member), created.CreateUserId);
    }

    [Fact]
    public async Task Editing_todo_text_emits_text_edited()
    {
        await UpdateTodoAsync(new { text = "Boil water", dueDate = World.TodoDueDate });

        var edited = await SingleEventAsync<TodoTextEditedEventV1>();

        Assert.Equal(World.TodoId, edited.Id);
        Assert.Equal(World.TodoText, edited.OldText);
        Assert.Equal("Boil water", edited.NewText);
        Assert.Equal(World.UserId(Actor.Member), edited.UpdateUserId);
    }

    [Fact]
    public async Task Clearing_the_due_date_emits_due_date_changed()
    {
        await UpdateTodoAsync(new { text = World.TodoText });

        var changed = await SingleEventAsync<TodoDueDateChangedEventV1>();

        Assert.Equal(World.TodoId, changed.Id);
        Assert.Equal(World.TodoDueDate, changed.OldDueDate);
        Assert.Null(changed.NewDueDate);
    }

    [Fact]
    public async Task Editing_text_and_due_date_emits_both_events()
    {
        await UpdateTodoAsync(new { text = "Boil water" });

        Assert.Equal(
            [typeof(TodoDueDateChangedEventV1).FullName, typeof(TodoTextEditedEventV1).FullName],
            (await GetOutboxAsync()).Select(m => m.Type).Order());
    }

    [Fact]
    public async Task Editing_only_notes_emits_nothing()
    {
        await UpdateTodoAsync(new { text = World.TodoText, dueDate = World.TodoDueDate, notes = "Bring pegs" });

        Assert.Empty(await GetOutboxAsync());
    }

    [Fact]
    public async Task Toggling_a_todo_emits_completed_then_uncompleted()
    {
        await SendOkAsync(HttpMethod.Post, $"{TodoUrl}/toggle-complete");
        var completed = await SingleEventAsync<TodoCompletedEventV1>();

        await ExecuteSqlAsync("DELETE FROM messaging.OutboxMessages");

        await SendOkAsync(HttpMethod.Post, $"{TodoUrl}/toggle-complete");
        var uncompleted = await SingleEventAsync<TodoUncompletedEventV1>();

        Assert.Equal(World.TodoId, completed.Id);
        Assert.Equal(World.UserId(Actor.Member), completed.CompletedByUserId);
        Assert.Equal(World.TodoId, uncompleted.Id);
        Assert.Equal(World.UserId(Actor.Member), uncompleted.UncompletedByUserId);
    }

    [Fact]
    public async Task Deleting_a_todo_emits_todo_deleted()
    {
        await SendOkAsync(HttpMethod.Delete, TodoUrl);

        var deleted = await SingleEventAsync<TodoDeletedEventV1>();

        Assert.Equal(World.TodoId, deleted.Id);
        Assert.Equal(World.TodoText, deleted.Text);
        Assert.Equal(World.UserId(Actor.Member), deleted.DeleteUserId);
    }

    [Theory]
    [MemberData(nameof(EmittingRequests))]
    public async Task Requests_leave_publishing_to_the_outbox_job(string endpoint, string body)
    {
        var response = await SendAsync(endpoint, body);

        await AssertStatusAsync(HttpStatusCode.OK, response);
        Assert.All(await GetOutboxAsync(), m => Assert.Null(m.ProcessedOnUtc));
        Assert.Empty(Fixture.Factory.ServiceBus.Sent);
    }

    [Theory]
    [MemberData(nameof(EmittingRequests))]
    public async Task Write_is_rolled_back_when_the_outbox_rejects_the_event(string endpoint, string body)
    {
        await AssertNothingIsWrittenWhileFailingAsync("messaging.OutboxMessages", endpoint, body);
    }

    [Theory]
    [MemberData(nameof(EmittingRequests))]
    public async Task Event_is_rolled_back_when_the_write_fails(string endpoint, string body)
    {
        // Deletes do not evaluate check constraints, so a foreign key blocks them instead.
        if (endpoint == "DeleteTodoV1")
        {
            await ExecuteSqlAsync($"""
                CREATE TABLE dbo.TodoBlocker (TodoId uniqueidentifier NOT NULL REFERENCES projectmgmt.Todos (Id));
                INSERT dbo.TodoBlocker VALUES ('{World.TodoId}');
                """);

            try
            {
                await AssertNothingIsWrittenAsync(endpoint, body);
            }
            finally
            {
                await ExecuteSqlAsync("DROP TABLE dbo.TodoBlocker");
            }

            return;
        }

        await AssertNothingIsWrittenWhileFailingAsync(
            endpoint == "CreateProjectV1" ? "projectmgmt.Projects" : "projectmgmt.Todos", endpoint, body);
    }

    private async Task AssertNothingIsWrittenWhileFailingAsync(string table, string endpoint, string body)
    {
        await ExecuteSqlAsync($"ALTER TABLE {table} WITH NOCHECK ADD CONSTRAINT CK_Test_Reject CHECK (1 = 0)");

        try
        {
            await AssertNothingIsWrittenAsync(endpoint, body);
        }
        finally
        {
            await ExecuteSqlAsync($"ALTER TABLE {table} DROP CONSTRAINT CK_Test_Reject");
        }
    }

    private async Task AssertNothingIsWrittenAsync(string endpoint, string body)
    {
        var before = await GetDatabaseStateAsync();

        var response = await SendAsync(endpoint, body);

        await AssertStatusAsync(HttpStatusCode.InternalServerError, response);
        Assert.Equal(before, await GetDatabaseStateAsync());
        Assert.Empty(await GetOutboxAsync());
    }

    private Task<HttpResponseMessage> SendAsync(string endpointName, string body)
    {
        var endpoint = EndpointCatalog.All[endpointName];

        return SendAsync(Actor.Member, endpoint.Method, endpoint.Path(World.Own), JsonNode.Parse(body));
    }

    private async Task<TEvent> SingleEventAsync<TEvent>()
    {
        var message = Assert.Single(await GetOutboxAsync());

        Assert.Equal(typeof(TEvent).FullName, message.Type);

        return JsonSerializer.Deserialize<TEvent>(message.Payload, JsonSerializerOptions.Web)!;
    }

    private async Task<HttpResponseMessage> SendOkAsync(HttpMethod method, string path, object? body = null)
    {
        var response = await SendAsync(Actor.Member, method, path, body);
        await AssertStatusAsync(HttpStatusCode.OK, response);

        return response;
    }

    private Task<HttpResponseMessage> UpdateTodoAsync(object body) => SendOkAsync(HttpMethod.Put, TodoUrl, body);

    private async Task<Guid> PostForIdAsync(string path, object body)
    {
        var response = await SendOkAsync(HttpMethod.Post, path, body);

        return (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();
    }
}
