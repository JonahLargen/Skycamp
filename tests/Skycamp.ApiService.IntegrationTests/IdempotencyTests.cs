using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Skycamp.ApiService.IntegrationTests.Infrastructure;
using Skycamp.ApiService.Jobs;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Skycamp.ApiService.IntegrationTests;

public sealed class IdempotencyTests(ApiFixture fixture) : ApiTest(fixture)
{
    private static readonly object _todo = new { text = "Boil water" };

    [Theory]
    [InlineData("CreateWorkspaceV1")]
    [InlineData("CreateProjectV1")]
    [InlineData("CreateTodoV1")]
    [InlineData("CreateBoardColumnV1")]
    [InlineData("CreateCommentV1")]
    public async Task Repeated_create_returns_the_stored_response(string endpointName)
    {
        var endpoint = EndpointCatalog.All[endpointName];
        Task<HttpResponseMessage> CreateAsync() => SendAsync(
            Actor.Owner, endpoint.Method, endpoint.Path(World.Own), endpoint.Body!(World.Own), ("Idempotency-Key", "key-1"));

        var first = await CreateAsync();
        var state = await GetDatabaseStateAsync();
        var second = await CreateAsync();

        Assert.False(first.Headers.Contains("Idempotency-Replayed"));
        Assert.Equal("true", second.Headers.GetValues("Idempotency-Replayed").Single());
        Assert.Equal(await ReadIdAsync(first), await ReadIdAsync(second));
        Assert.Equal(state, await GetDatabaseStateAsync());
    }

    [Fact]
    public async Task Creates_without_a_key_or_with_another_key_are_separate()
    {
        foreach (var key in new[] { null, null, "key-1", "KEY-1" })
        {
            await ReadIdAsync(await CreateTodoAsync(Actor.Owner, key));
        }

        Assert.Equal(4, await CountTodosAsync());
    }

    [Fact]
    public async Task Key_cannot_be_reused_for_another_body_or_endpoint()
    {
        await ReadIdAsync(await CreateTodoAsync(Actor.Owner, "key-1"));

        var otherBody = await CreateTodoAsync(Actor.Owner, "key-1", new { text = "Fry eggs" });
        var otherEndpoint = await SendAsync(
            Actor.Owner, HttpMethod.Post, "/projectmanagement/workspaces", new { name = "Boil water" }, ("Idempotency-Key", "key-1"));

        foreach (var response in new[] { otherBody, otherEndpoint })
        {
            await AssertStatusAsync(HttpStatusCode.UnprocessableEntity, response);
            await AssertProblemAsync(response, "idempotency-key-reused");
        }

        Assert.Equal(1, await CountTodosAsync());
    }

    [Fact]
    public async Task Keys_of_different_users_do_not_meet()
    {
        var mine = await ReadIdAsync(await CreateTodoAsync(Actor.Owner, "key-1"));
        var theirs = await ReadIdAsync(await CreateTodoAsync(Actor.Admin, "key-1"));

        Assert.NotEqual(mine, theirs);
    }

    [Fact]
    public async Task Second_request_is_told_that_the_first_is_in_progress()
    {
        HttpResponseMessage? second = null;
        Fixture.Factory.Interference.BeforeNextSave(async () => second = await CreateTodoAsync(Actor.Owner, "key-1"));

        await ReadIdAsync(await CreateTodoAsync(Actor.Owner, "key-1"));

        await AssertStatusAsync(HttpStatusCode.Conflict, second!);
        await AssertProblemAsync(second!, "idempotency-in-progress");
        Assert.Equal(1, await CountTodosAsync());
    }

    [Fact]
    public async Task Concurrent_requests_create_once()
    {
        var responses = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => CreateTodoAsync(Actor.Owner, "key-1")));

        Assert.All(responses, r => Assert.Contains(r.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }));
        Assert.Contains(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(1, await CountTodosAsync());
        Assert.Single(await GetOutboxAsync());
    }

    [Fact]
    public async Task Failed_create_can_be_sent_again()
    {
        Fixture.Factory.Interference.FailNextSave(new InvalidOperationException());
        await AssertStatusAsync(HttpStatusCode.InternalServerError, await CreateTodoAsync(Actor.Owner, "key-1"));

        await ReadIdAsync(await CreateTodoAsync(Actor.Owner, "key-1"));

        Assert.Equal(1, await CountTodosAsync());
    }

    [Fact]
    public async Task Rejected_create_leaves_the_key_free()
    {
        await AssertStatusAsync(HttpStatusCode.Forbidden, await CreateTodoAsync(Actor.Viewer, "key-1"));
        await ExecuteSqlAsync($"UPDATE projectmgmt.ProjectUsers SET RoleName = 'Member' WHERE UserId = '{World.UserId(Actor.Viewer)}'");

        await ReadIdAsync(await CreateTodoAsync(Actor.Viewer, "key-1", new { text = "Fry eggs" }));
    }

    [Theory]
    [InlineData("has space")]
    [InlineData("129")]
    public async Task Invalid_key_is_rejected(string key)
    {
        var response = await CreateTodoAsync(Actor.Owner, key == "129" ? new string('a', 129) : key);

        await AssertStatusAsync(HttpStatusCode.BadRequest, response);
        await AssertProblemAsync(response, "idempotency-key-invalid");
    }

    [Fact]
    public async Task Expired_key_is_forgotten_even_before_cleanup()
    {
        var first = await ReadIdAsync(await CreateTodoAsync(Actor.Owner, "key-1"));
        await ExecuteSqlAsync("UPDATE messaging.IdempotentRequests SET ExpiresUtc = DATEADD(second, -1, SYSUTCDATETIME())");

        var second = await ReadIdAsync(await CreateTodoAsync(Actor.Owner, "key-1", new { text = "Fry eggs" }));
        var third = await ReadIdAsync(await CreateTodoAsync(Actor.Owner, "key-1", new { text = "Fry eggs" }));

        Assert.NotEqual(first, second);
        Assert.Equal(second, third);
    }

    [Fact]
    public async Task Cleanup_deletes_expired_keys_only()
    {
        await ReadIdAsync(await CreateTodoAsync(Actor.Owner, "old"));
        await ExecuteSqlAsync("UPDATE messaging.IdempotentRequests SET ExpiresUtc = DATEADD(second, -1, SYSUTCDATETIME())");
        await ReadIdAsync(await CreateTodoAsync(Actor.Owner, "new"));
        await using var scope = Fixture.Factory.Services.CreateAsyncScope();

        await ActivatorUtilities.CreateInstance<IdempotencyCleanupJob>(scope.ServiceProvider).DeleteExpiredRequestsAsync(Ct);

        await using var db = Fixture.CreateDbContext();
        Assert.Equal("new", (await db.IdempotentRequests.SingleAsync(Ct)).Key);
    }

    private Task<HttpResponseMessage> CreateTodoAsync(Actor actor, string? key, object? body = null) =>
        SendAsync(actor, HttpMethod.Post, ProjectTodosUrl, body ?? _todo, ("Idempotency-Key", key));

    private static async Task<Guid> ReadIdAsync(HttpResponseMessage response)
    {
        await AssertStatusAsync(HttpStatusCode.OK, response);

        return (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();
    }

    private async Task<int> CountTodosAsync()
    {
        await using var db = Fixture.CreateDbContext();

        return await db.Todos.CountAsync(t => t.Text == "Boil water", Ct);
    }
}
