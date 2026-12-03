using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Skycamp.ApiService.Common.Caching;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Features.ProjectManagement.GetWorkspaceUsers;
using Skycamp.ApiService.IntegrationTests.Infrastructure;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Testcontainers.Redis;

namespace Skycamp.ApiService.IntegrationTests;

public sealed class CachingTests(ApiFixture fixture) : ApiTest(fixture)
{
    public static TheoryData<string> CachedEndpoints() => ["GetWorkspaceUsersV1", "GetProjectByIdV1", "GetTodosByProjectV1"];

    [Fact]
    public async Task Concurrent_requests_on_two_hosts_load_once()
    {
        var loads = new LoadProbe { Delay = TimeSpan.FromMilliseconds(300) };
        await using var first = CreateHost(loads);
        await using var second = CreateHost(loads);
        var clients = new[] { first.Client, second.Client };

        var responses = await Task.WhenAll(Enumerable.Range(0, 40).Select(i => GetUsersAsync(clients[i % 2], Actor.Owner)));

        Assert.All(responses, r => Assert.Equal(5, r.Count));
        Assert.Equal(1, loads.Count);
    }

    [Fact]
    public async Task Abandoned_request_does_not_fail_the_ones_that_share_its_load()
    {
        var loads = new LoadProbe { Gate = new TaskCompletionSource() };
        await using var host = CreateHost(loads);
        using var abandoned = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        var first = GetUsersAsync(host.Client, Actor.Owner, abandoned.Token);
        await loads.Started.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        var second = GetUsersAsync(host.Client, Actor.Admin);

        await abandoned.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        loads.Gate.SetResult();

        Assert.Equal(5, (await second).Count);
    }

    [Theory]
    [MemberData(nameof(CachedEndpoints))]
    public async Task Filled_cache_does_not_open_a_resource(string endpointName)
    {
        var endpoint = EndpointCatalog.All[endpointName];
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Owner, HttpMethod.Get, endpoint.Path(World.Own)));

        foreach (var actor in Enum.GetValues<Actor>())
        {
            await AssertStatusAsync(endpoint.ExpectedFor(actor), await SendAsync(actor, HttpMethod.Get, endpoint.Path(World.Own)));
        }
    }

    [Fact]
    public async Task Caller_sees_their_own_role()
    {
        foreach (var actor in new[] { Actor.Owner, Actor.Viewer, Actor.Admin })
        {
            var project = await GetJsonAsync(actor, ProjectUrl);

            Assert.Equal(actor.ToString(), project.GetProperty("roleName").GetString());
        }
    }

    [Fact]
    public async Task Removed_member_loses_access_on_every_host_at_once()
    {
        await using var other = CreateHost();
        Assert.Equal(HttpStatusCode.OK, (await GetAsync(other.Client, Actor.Viewer, ProjectTodosUrl)).StatusCode);
        Assert.Contains(World.UserId(Actor.Viewer), await GetProjectUsersAsync(other.Client));

        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Owner, HttpMethod.Delete, $"{WorkspaceUrl}/users/{World.UserId(Actor.Viewer)}"));

        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync(other.Client, Actor.Viewer, $"{WorkspaceUrl}/users")).StatusCode);
        Assert.DoesNotContain(World.UserId(Actor.Viewer), await GetProjectUsersAsync(other.Client));
        Assert.DoesNotContain(World.UserId(Actor.Viewer), await GetUsersAsync(other.Client, Actor.Owner));
    }

    [Fact]
    public async Task Change_is_visible_on_every_host_at_once()
    {
        await using var other = CreateHost();
        Assert.Equal(1, await CountTodosAsync(other.Client));

        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Member, HttpMethod.Post, ProjectTodosUrl, new { text = "Boil water" }));
        Assert.Equal(2, await CountTodosAsync(other.Client));

        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Member, HttpMethod.Delete, TodoUrl));
        Assert.Equal(1, await CountTodosAsync(other.Client));
    }

    [Fact]
    public async Task Renamed_user_is_visible_in_cached_members()
    {
        await AssertStatusAsync(HttpStatusCode.OK, await SyncAsync("Ada"));
        await ExecuteSqlAsync($"INSERT projectmgmt.WorkspaceUsers (WorkspaceId, UserId, RoleName, JoinedUtc) SELECT '{World.WorkspaceId}', Id, 'Viewer', SYSUTCDATETIME() FROM AspNetUsers WHERE UserName = 'auth0|newcomer'");
        Assert.Contains("Ada", await GetUserNamesAsync());

        await AssertStatusAsync(HttpStatusCode.OK, await SyncAsync("Grace"));

        Assert.Contains("Grace", await GetUserNamesAsync());
    }

    [Fact]
    public async Task Rolled_back_change_keeps_the_entry()
    {
        var loads = new LoadProbe();
        await using var host = CreateHost(loads);
        await GetUsersAsync(host.Client, Actor.Owner);

        await using (var scope = host.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                await using var transaction = await db.Database.BeginTransactionAsync(Ct);
                db.WorkspaceUsers.Remove(await db.WorkspaceUsers.SingleAsync(u => u.UserId == World.UserId(Actor.Viewer), Ct));
                await db.SaveChangesAsync(Ct);
                await transaction.RollbackAsync(Ct);
            });
        }

        Assert.Equal(5, (await GetUsersAsync(host.Client, Actor.Owner)).Count);
        Assert.Equal(1, loads.Count);
    }

    // The reader has the old rows in hand when the change is committed, and stores them afterwards.
    [Fact]
    public async Task Stale_read_that_is_stored_after_an_invalidation_is_not_served()
    {
        var loads = new LoadProbe { Gate = new TaskCompletionSource(), BlocksAfterReading = true };
        await using var slow = CreateHost(loads);
        var reading = GetUsersAsync(slow.Client, Actor.Owner);
        await loads.Started.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);

        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Owner, HttpMethod.Delete, $"{WorkspaceUrl}/users/{World.UserId(Actor.Viewer)}"));
        loads.Gate.SetResult();

        Assert.Equal(5, (await reading).Count);
        Assert.Equal(4, (await GetUsersAsync(slow.Client, Actor.Owner)).Count);
        Assert.Equal(4, (await GetJsonAsync(Actor.Owner, $"{WorkspaceUrl}/users")).GetProperty("users").GetArrayLength());
    }

    [Fact]
    public async Task Outage_falls_back_to_the_database_and_leaves_nothing_stale_behind()
    {
        await using var redis = new RedisBuilder(ApiFixture.RedisImage).Build();
        await redis.StartAsync(Ct);
        await using var host = CreateHost(redis: redis.GetConnectionString(), breakDuration: TimeSpan.FromMilliseconds(500));
        using var requests = new MetricCollector<long>(host.Factory.Services.GetRequiredService<IMeterFactory>(), CacheMetrics.MeterName, "skycamp.cache.requests");
        Assert.Equal(5, (await GetUsersAsync(host.Client, Actor.Owner)).Count);
        Assert.Equal(5, (await GetUsersAsync(host.Client, Actor.Owner)).Count);

        await redis.PauseAsync(Ct);

        try
        {
            var started = Stopwatch.GetTimestamp();
            Assert.Equal(HttpStatusCode.OK, (await SendAsync(host.Client, Actor.Owner, HttpMethod.Delete, $"{WorkspaceUrl}/users/{World.UserId(Actor.Viewer)}")).StatusCode);

            for (var i = 0; i < 10; i++)
            {
                Assert.Equal(4, (await GetUsersAsync(host.Client, Actor.Owner)).Count);
            }

            Assert.InRange(Stopwatch.GetElapsedTime(started), TimeSpan.Zero, TimeSpan.FromSeconds(10));
        }
        finally
        {
            await redis.UnpauseAsync(Ct);
        }

        // Redis still holds the entry from before the outage. Wait until the cache is in use again.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));

        do
        {
            Assert.Equal(4, (await GetUsersAsync(host.Client, Actor.Owner, timeout.Token)).Count);
        }
        while (Outcome(requests) == "bypass");

        Assert.Equal(["miss", "hit", "bypass"], requests.GetMeasurementSnapshot().Take(3).Select(m => (string)m.Tags["outcome"]!));

        static string Outcome(MetricCollector<long> collector) => (string)collector.LastMeasurement!.Tags["outcome"]!;
    }

    [Fact]
    public async Task Host_starts_and_serves_without_redis()
    {
        await using var host = CreateHost(redis: "127.0.0.1:1");

        Assert.Equal(5, (await GetUsersAsync(host.Client, Actor.Owner)).Count);
        Assert.Equal(5, (await GetUsersAsync(host.Client, Actor.Owner)).Count);
    }

    private Host CreateHost(LoadProbe? loads = null, string? redis = null, TimeSpan? breakDuration = null)
    {
        var factory = Fixture.CreateFactory(
            redis,
            services =>
            {
                services.Configure<CacheOptions>(o =>
                {
                    // Slow machines must not turn a wait for another node into a second load.
                    o.LoadWait = TimeSpan.FromSeconds(20);
                    o.RedisBreakDuration = breakDuration ?? o.RedisBreakDuration;
                    o.RedisTimeout = redis is null ? TimeSpan.FromSeconds(5) : o.RedisTimeout;
                });

                if (loads is not null)
                {
                    services.AddSingleton(loads);
                    services.AddScoped<GetWorkspaceUsersLoader>();
                    services.AddScoped<ICachedQueryLoader<GetWorkspaceUsersQuery, GetWorkspaceUsersResult>, ProbedLoader>();
                }
            });

        return new Host(factory, factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false }));
    }

    private Task<HttpResponseMessage> SyncAsync(string displayName) => SendAsync(
        Actor.Operator,
        HttpMethod.Post,
        "/users/sync",
        new { loginProvider = "Auth0", providerKey = "auth0|newcomer", email = "newcomer@example.test", displayName });

    private async Task<List<string?>> GetUserNamesAsync() =>
        [.. (await GetJsonAsync(Actor.Owner, $"{WorkspaceUrl}/users")).GetProperty("users").EnumerateArray().Select(u => u.GetProperty("displayName").GetString())];

    private Task<List<string>> GetUsersAsync(HttpClient client, Actor actor, CancellationToken? ct = null) =>
        GetIdsAsync(client, actor, $"{WorkspaceUrl}/users", "userId", ct ?? Ct);

    private Task<List<string>> GetProjectUsersAsync(HttpClient client) => GetIdsAsync(client, Actor.Owner, ProjectUrl, "id", Ct);

    private static async Task<List<string>> GetIdsAsync(HttpClient client, Actor actor, string path, string property, CancellationToken ct)
    {
        var response = await SendAsync(client, actor, HttpMethod.Get, path, ct);
        await AssertStatusAsync(HttpStatusCode.OK, response);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        return [.. json.GetProperty("users").EnumerateArray().Select(u => u.GetProperty(property).GetString()!)];
    }

    private async Task<int> CountTodosAsync(HttpClient client)
    {
        var json = await (await GetAsync(client, Actor.Owner, ProjectTodosUrl)).Content.ReadFromJsonAsync<JsonElement>(Ct);

        return json.GetProperty("todos").GetArrayLength();
    }

    private static Task<HttpResponseMessage> GetAsync(HttpClient client, Actor actor, string path) => SendAsync(client, actor, HttpMethod.Get, path, Ct);

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, Actor actor, HttpMethod method, string path, CancellationToken? ct = null)
    {
        using var request = new HttpRequestMessage(method, $"{path}/v1");
        request.Headers.Add(TestAuthHandler.SubjectHeader, World.Subject(actor));

        return await client.SendAsync(request, ct ?? Ct);
    }

    private sealed record Host(ApiFactory Factory, HttpClient Client) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await Factory.DisposeAsync();
        }
    }

    private sealed class LoadProbe
    {
        private int _count;

        public int Count => _count;

        public TimeSpan Delay { get; init; }

        public TaskCompletionSource? Gate { get; init; }

        public bool BlocksAfterReading { get; init; }

        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<T> RunAsync<T>(Func<Task<T>> load, CancellationToken ct)
        {
            Interlocked.Increment(ref _count);

            var early = BlocksAfterReading ? await load() : default;

            Started.TrySetResult();
            await Task.Delay(Delay, ct);

            if (Gate is not null)
            {
                await Gate.Task.WaitAsync(ct);
            }

            return BlocksAfterReading ? early! : await load();
        }
    }

    private sealed class ProbedLoader(LoadProbe probe, GetWorkspaceUsersLoader inner) : ICachedQueryLoader<GetWorkspaceUsersQuery, GetWorkspaceUsersResult>
    {
        public Task<GetWorkspaceUsersResult> LoadAsync(GetWorkspaceUsersQuery query, CancellationToken ct) =>
            probe.RunAsync(() => inner.LoadAsync(query, ct), ct);
    }
}
