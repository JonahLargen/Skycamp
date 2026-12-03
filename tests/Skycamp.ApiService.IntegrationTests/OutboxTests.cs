using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.IntegrationTests.Infrastructure;
using Skycamp.Contracts.Events;
using Skycamp.Contracts.Serialization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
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
        { "MoveTodoV1", "null" },
        { "CreateCommentV1", "null" },
        { "UpdateCommentV1", "null" },
        { "DeleteCommentV1", "null" },
        { "DeleteTodoV1", "null" }
    };

    [Fact]
    public async Task Creating_a_project_emits_project_created()
    {
        var id = await PostForIdAsync($"{WorkspaceUrl}/projects", new { name = " Summit push ", description = "Top", isAllAccess = true });

        var created = await SingleEventAsync<ProjectCreatedEventV1>();

        Assert.Equal(id, created.ProjectId);
        Assert.Equal("Summit push", created.ProjectName);
        Assert.Equal("Top", created.Description);
        Assert.True(created.IsAllAccess);
        Assert.Equal(World.UserId(Actor.Member), created.ActorUserId);
        Assert.Equal("The Member", created.ActorDisplayName);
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

        Assert.Equal(id, created.TodoId);
        Assert.Equal(World.ProjectId, created.ProjectId);
        Assert.Equal(World.ProjectName, created.ProjectName);
        Assert.Equal("Boil water", created.Text);
        Assert.Equal(new DateOnly(2030, 7, 1), created.DueDate);
        Assert.Equal(World.UserId(Actor.Viewer), created.PrimaryAssigneeId);
        Assert.Equal("The Viewer", created.PrimaryAssigneeDisplayName);
        Assert.Equal("Use the stream", created.Notes);
        Assert.Equal(World.UserId(Actor.Member), created.ActorUserId);
    }

    [Fact]
    public async Task Editing_todo_text_emits_text_edited()
    {
        await UpdateTodoAsync(new { text = "Boil water", dueDate = World.TodoDueDate });

        var edited = await SingleEventAsync<TodoTextEditedEventV1>();

        Assert.Equal(World.TodoId, edited.TodoId);
        Assert.Equal(World.TodoText, edited.OldText);
        Assert.Equal("Boil water", edited.NewText);
        Assert.Equal(World.UserId(Actor.Member), edited.ActorUserId);
    }

    [Fact]
    public async Task Clearing_the_due_date_emits_due_date_changed()
    {
        await UpdateTodoAsync(new { text = World.TodoText });

        var changed = await SingleEventAsync<TodoDueDateChangedEventV1>();

        Assert.Equal(World.TodoId, changed.TodoId);
        Assert.Equal(World.TodoDueDate, changed.OldDueDate);
        Assert.Null(changed.NewDueDate);
    }

    [Fact]
    public async Task Editing_text_and_due_date_emits_both_events()
    {
        await UpdateTodoAsync(new { text = "Boil water" });

        Assert.Equal(
            ["todo.due-date-changed.v1", "todo.text-edited.v1"],
            (await GetOutboxAsync()).Select(m => m.Type).Order());
    }

    [Fact]
    public async Task Assigning_a_todo_to_someone_else_emits_assigned()
    {
        await UpdateTodoAsync(new { text = World.TodoText, dueDate = World.TodoDueDate, primaryAssigneeId = World.UserId(Actor.Admin) });

        var assigned = await SingleEventAsync<TodoAssignedEventV1>();

        Assert.Equal(World.TodoId, assigned.TodoId);
        Assert.Equal(World.UserId(Actor.Owner), assigned.OldAssigneeId);
        Assert.Equal((World.UserId(Actor.Admin), "The Admin"), (assigned.AssigneeId, assigned.AssigneeDisplayName));
    }

    [Fact]
    public async Task Keeping_the_assignee_emits_nothing()
    {
        await UpdateTodoAsync(new { text = World.TodoText, dueDate = World.TodoDueDate, primaryAssigneeId = World.UserId(Actor.Owner) });

        Assert.Empty(await GetOutboxAsync());
    }

    [Fact]
    public async Task Archiving_emits_archived()
    {
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Owner, HttpMethod.Post, $"{ProjectUrl}/archive"));

        Assert.Equal(World.UserId(Actor.Owner), (await SingleEventAsync<ProjectArchivedEventV1>()).ActorUserId);
    }

    [Fact]
    public async Task Changing_a_project_role_emits_role_changed()
    {
        var path = $"{ProjectUrl}/users/{World.UserId(Actor.Viewer)}";
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Owner, HttpMethod.Put, path, new { roleName = "Viewer" }));
        Assert.Empty(await GetOutboxAsync());

        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Owner, HttpMethod.Put, path, new { roleName = "Member" }));

        var changed = await SingleEventAsync<ProjectRoleChangedEventV1>();
        Assert.Equal((World.UserId(Actor.Viewer), "The Viewer"), (changed.UserId, changed.UserDisplayName));
        Assert.Equal(("Viewer", "Member"), (changed.OldRoleName, changed.NewRoleName));
    }

    [Fact]
    public async Task Changing_a_workspace_role_emits_role_changed()
    {
        var path = $"{WorkspaceUrl}/users/{World.UserId(Actor.Viewer)}";
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Owner, HttpMethod.Put, path, new { roleName = "Viewer" }));
        Assert.Empty(await GetOutboxAsync());

        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Owner, HttpMethod.Put, path, new { roleName = "Member" }));

        var message = Assert.Single(await GetOutboxAsync());
        var changed = Assert.IsType<WorkspaceRoleChangedEventV1>(IntegrationEventSerializer.Deserialize(message.Type, Encoding.UTF8.GetBytes(message.Payload)));
        Assert.Equal((World.WorkspaceId, World.UserId(Actor.Viewer)), (changed.WorkspaceId, changed.UserId));
        Assert.Equal(("Viewer", "Member"), (changed.OldRoleName, changed.NewRoleName));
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

        Assert.Equal(World.TodoId, completed.TodoId);
        Assert.Equal(World.UserId(Actor.Member), completed.ActorUserId);
        Assert.Equal(World.TodoId, uncompleted.TodoId);
        Assert.Equal(World.UserId(Actor.Member), uncompleted.ActorUserId);
    }

    [Fact]
    public async Task Deleting_a_todo_emits_todo_deleted()
    {
        await SendOkAsync(HttpMethod.Delete, TodoUrl);

        var deleted = await SingleEventAsync<TodoDeletedEventV1>();

        Assert.Equal(World.TodoId, deleted.TodoId);
        Assert.Equal(World.TodoText, deleted.Text);
        Assert.Equal(World.UserId(Actor.Member), deleted.ActorUserId);
    }

    [Fact]
    public async Task Deleting_a_project_emits_project_deleted()
    {
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Admin, HttpMethod.Delete, ProjectUrl));

        var deleted = await SingleEventAsync<ProjectDeletedEventV1>();

        Assert.Equal((World.WorkspaceId, World.ProjectId, World.ProjectName), (deleted.WorkspaceId, deleted.ProjectId, deleted.ProjectName));
        Assert.Equal((World.UserId(Actor.Admin), "The Admin"), (deleted.ActorUserId, deleted.ActorDisplayName));
        Assert.True(deleted.IsAllAccess);
        Assert.Equal(
            new[] { Actor.Owner, Actor.Admin, Actor.Member, Actor.Viewer }.Select(World.UserId).Order(),
            deleted.MemberUserIds.Order());
    }

    [Fact]
    public async Task Deleting_a_workspace_emits_project_deleted_for_each_project()
    {
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Owner, HttpMethod.Delete, WorkspaceUrl));

        var messages = await GetOutboxAsync();
        var deleted = messages.Select(m => IntegrationEventSerializer.Deserialize(m.Type, Encoding.UTF8.GetBytes(m.Payload)));

        Assert.Equal(
            new[] { World.ProjectId, World.ArchivedProjectId }.Order(),
            deleted.Select(e => Assert.IsType<ProjectDeletedEventV1>(e).ProjectId).Order());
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
                await AssertNothingIsWrittenAsync(endpoint, body, HttpStatusCode.Conflict);
            }
            finally
            {
                await ExecuteSqlAsync("DROP TABLE dbo.TodoBlocker");
            }

            return;
        }

        await AssertNothingIsWrittenWhileFailingAsync(
            endpoint switch
            {
                "CreateProjectV1" => "projectmgmt.Projects",
                "CreateCommentV1" or "UpdateCommentV1" or "DeleteCommentV1" => "projectmgmt.TodoComments",
                _ => "projectmgmt.Todos"
            },
            endpoint,
            body);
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

    private async Task AssertNothingIsWrittenAsync(string endpoint, string body, HttpStatusCode status = HttpStatusCode.InternalServerError)
    {
        var before = await GetDatabaseStateAsync();

        var response = await SendAsync(endpoint, body);

        await AssertStatusAsync(status, response);
        Assert.Equal(before, await GetDatabaseStateAsync());
        Assert.Empty(await GetOutboxAsync());
    }

    private Task<HttpResponseMessage> SendAsync(string endpointName, string body)
    {
        var endpoint = EndpointCatalog.All[endpointName];

        return SendAsync(Actor.Member, endpoint.Method, endpoint.Path(World.Own), JsonNode.Parse(body) ?? endpoint.Body?.Invoke(World.Own));
    }

    private async Task<TEvent> SingleEventAsync<TEvent>()
        where TEvent : ProjectEvent
    {
        var message = Assert.Single(await GetOutboxAsync());

        var integrationEvent = Assert.IsType<TEvent>(
            IntegrationEventSerializer.Deserialize(message.Type, Encoding.UTF8.GetBytes(message.Payload)));

        Assert.Equal(message.Id, integrationEvent.EventId);
        Assert.Equal(World.WorkspaceId, integrationEvent.WorkspaceId);

        return integrationEvent;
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
