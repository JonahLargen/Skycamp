using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NSwag.Generation;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;
using Skycamp.ApiService.IntegrationTests.Infrastructure;
using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Skycamp.ApiService.IntegrationTests;

public sealed class OperationsTests(ApiFixture fixture) : ApiTest(fixture)
{
    private static readonly JsonSerializerOptions _indented = new() { WriteIndented = true };

    private const string WorkspacesPath = "/projectmanagement/workspaces/v1";

    [Fact]
    public async Task Requests_beyond_the_limit_are_told_when_to_retry()
    {
        await using var factory = CreateFactory(("Operations:RateLimitBurst", "3"), ("Operations:RateLimitPerSecond", "1"));
        using var client = factory.CreateClient();

        // One token comes back per second, so a slow run takes a few more requests than the burst.
        HttpResponseMessage response;
        var attempts = 0;

        do
        {
            response = await SendAsync(client, Actor.Owner, HttpMethod.Get, WorkspacesPath);
            attempts++;
        }
        while (response.StatusCode == HttpStatusCode.OK && attempts < 200);

        await AssertStatusAsync(HttpStatusCode.TooManyRequests, response);
        await AssertProblemAsync(response, "too-many-requests");
        Assert.InRange(response.Headers.RetryAfter!.Delta!.Value, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(client, Actor.Admin, HttpMethod.Get, WorkspacesPath));
    }

    // The test server has no body limit of its own.
    [Fact]
    public async Task Oversized_body_is_rejected()
    {
        await using var factory = CreateFactory(("Operations:MaxRequestBodySize", "2048"));
        factory.UseKestrel(0);
        factory.StartServer();
        using var client = factory.CreateClient();

        var response = await SendAsync(client, Actor.Owner, HttpMethod.Post, WorkspacesPath, new { name = new string('a', 4096) });

        await AssertStatusAsync(HttpStatusCode.RequestEntityTooLarge, response);
    }

    [Fact]
    public async Task Slow_request_times_out_and_changes_nothing()
    {
        await using var factory = CreateFactory(("Operations:RequestTimeout", "00:00:01"));
        using var client = factory.CreateClient();
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(client, Actor.Owner, HttpMethod.Get, WorkspacesPath));
        factory.Interference.BeforeNextSave(() => Task.Delay(TimeSpan.FromSeconds(2), Ct));

        var response = await SendAsync(client, Actor.Owner, HttpMethod.Post, WorkspacesPath, new { name = "Too late" });

        await AssertStatusAsync(HttpStatusCode.GatewayTimeout, response);
        await AssertProblemAsync(response, "gateway-timeout");
        await using var db = Fixture.CreateDbContext();
        Assert.False(await db.Workspaces.AnyAsync(w => w.Name == "Too late", Ct));
    }

    [Fact]
    public async Task Request_that_waits_for_the_database_times_out()
    {
        await using var factory = CreateFactory(("Operations:RequestTimeout", "00:00:01"));
        using var client = factory.CreateClient();
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(client, Actor.Owner, HttpMethod.Get, WorkspacesPath));
        await using var db = Fixture.CreateDbContext();
        await using var transaction = await db.Database.BeginTransactionAsync(Ct);
        await db.LockWorkspaceMembersAsync(World.WorkspaceId, Ct);
        await db.Workspaces.ExecuteUpdateAsync(s => s.SetProperty(w => w.Description, "Locked"), Ct);

        // One waits for a lock that it takes itself, the other for the update behind a save.
        await AssertTimesOutAsync(HttpMethod.Delete, $"{WorkspaceUrl}/users/{World.UserId(Actor.Viewer)}/v1");
        await AssertTimesOutAsync(HttpMethod.Put, $"{WorkspaceUrl}/v1", new { name = "Too late" });

        async Task AssertTimesOutAsync(HttpMethod method, string path, object? body = null)
        {
            using var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
            request.Headers.Add(TestAuthHandler.SubjectHeader, World.Subject(Actor.Owner));
            request.Headers.Add("If-Match", "*");

            var response = await client.SendAsync(request, Ct);

            await AssertStatusAsync(HttpStatusCode.GatewayTimeout, response);
            await AssertProblemAsync(response, "gateway-timeout");
        }
    }

    [Theory]
    [InlineData(Actor.Owner, HttpStatusCode.OK)]
    [InlineData(Actor.Stranger, HttpStatusCode.Forbidden)]
    [InlineData(Actor.Anonymous, HttpStatusCode.Unauthorized)]
    public async Task Every_response_carries_security_headers(Actor actor, HttpStatusCode status)
    {
        var response = await SendAsync(actor, HttpMethod.Get, "/projectmanagement/workspaces");

        await AssertStatusAsync(status, response);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.Contains("default-src 'none'", response.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Response_is_compressed_on_request()
    {
        var response = await SendAsync(Actor.Owner, HttpMethod.Get, WorkspaceUrl + "/users", null, ("Accept-Encoding", "br"));

        await AssertStatusAsync(HttpStatusCode.OK, response);
        Assert.Equal(["br"], response.Content.Headers.ContentEncoding);
    }

    [Theory]
    [InlineData(Actor.Anonymous, HttpStatusCode.Unauthorized)]
    [InlineData(Actor.Owner, HttpStatusCode.Forbidden)]
    [InlineData(Actor.Operator, HttpStatusCode.OK)]
    public async Task Dashboard_is_for_operators(Actor actor, HttpStatusCode expected)
    {
        using var client = Fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        await AssertStatusAsync(expected, await SendAsync(client, actor, HttpMethod.Get, "/hangfire"));
        await AssertStatusAsync(expected, await SendAsync(client, actor, HttpMethod.Get, "/hangfire/recurring"));
    }

    [Fact]
    public async Task Missing_redis_degrades_readiness_without_failing_it()
    {
        await using var factory = Fixture.CreateFactory(redis: "127.0.0.1:1");
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health", Ct);

        await AssertStatusAsync(HttpStatusCode.OK, response);
        Assert.Equal("Degraded", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Missing_database_fails_readiness_but_not_liveness()
    {
        await using var factory = Fixture.CreateFactory();
        using var client = factory.CreateClient();

        // The host needs a database to start, so it is taken away from this host's health check only.
        await using var broken = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.ConfigureDbContext<ApplicationDbContext>(options => options.AddInterceptors(new ConnectionFailure()))));
        using var brokenClient = broken.CreateClient();

        await AssertStatusAsync(HttpStatusCode.ServiceUnavailable, await brokenClient.GetAsync("/health", Ct));
        await AssertStatusAsync(HttpStatusCode.OK, await brokenClient.GetAsync("/alive", Ct));
        await AssertStatusAsync(HttpStatusCode.OK, await client.GetAsync("/health", Ct));
    }

    [Fact]
    public async Task Stopping_host_is_not_ready()
    {
        var delay = new StopGate();
        await using var factory = Fixture.CreateFactory(configure: services => services.AddSingleton<IHostedService>(delay));
        using var client = factory.CreateClient();
        factory.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();

        try
        {
            await AssertStatusAsync(HttpStatusCode.ServiceUnavailable, await client.GetAsync("/health", Ct));
            await AssertStatusAsync(HttpStatusCode.OK, await client.GetAsync("/alive", Ct));
        }
        finally
        {
            delay.Release();
        }
    }

    // Set SKYCAMP_UPDATE_OPENAPI=1 to accept a change of the contract.
    [Fact]
    public async Task Committed_contract_matches_the_code()
    {
        var root = FindRepositoryRoot();
        var committed = Path.Combine(root, "src", "Skycamp.ApiService", "openapi", "v1.json");
        var document = await Fixture.Factory.Services.GetRequiredService<IOpenApiDocumentGenerator>().GenerateAsync("v1");
        var generated = Canonicalize(JsonNode.Parse(document.ToJson())!)!.ToJsonString(_indented).ReplaceLineEndings("\n") + "\n";

        // CI uploads this folder.
        var output = Directory.CreateDirectory(Path.Combine(root, "artifacts", "openapi"));
        await File.WriteAllTextAsync(Path.Combine(output.FullName, "v1.json"), generated, Ct);

        if (Environment.GetEnvironmentVariable("SKYCAMP_UPDATE_OPENAPI") == "1")
        {
            await File.WriteAllTextAsync(committed, generated, Ct);
        }

        var expected = (await File.ReadAllTextAsync(committed, Ct)).ReplaceLineEndings("\n");
        var difference = generated.Split('\n').Zip(expected.Split('\n')).FirstOrDefault(p => p.First != p.Second);
        Assert.True(
            expected == generated,
            $"{committed} is out of date, starting with '{difference.First}' instead of '{difference.Second}'. Run this test with SKYCAMP_UPDATE_OPENAPI=1.");
    }

    // The order in which the generator finds endpoints and types differs between platforms.
    private static JsonNode? Canonicalize(JsonNode? node) => node switch
    {
        JsonObject o => new JsonObject(o.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => KeyValuePair.Create(p.Key, Canonicalize(p.Value)))),
        JsonArray a => new JsonArray([.. a.Select(Canonicalize)]),
        _ => node?.DeepClone()
    };

    // The removal starts between a handler's checks and its save, and has to wait for it.
    [Theory]
    [InlineData("CreateProjectV1", Actor.Member)]
    [InlineData("AddProjectUserV1", Actor.Colleague)]
    [InlineData("JoinAllAccessProjectV1", Actor.Colleague)]
    public async Task Removed_workspace_member_keeps_no_project(string endpointName, Actor member)
    {
        var endpoint = EndpointCatalog.All[endpointName];
        Task<HttpResponseMessage>? removal = null;
        Fixture.Factory.Interference.BeforeNextSave(async () =>
        {
            removal = SendAsync(Actor.Owner, HttpMethod.Delete, $"{WorkspaceUrl}/users/{World.UserId(member)}");
            await WaitUntilBlockedOrDoneAsync(removal);
        });
        var actor = endpointName == "AddProjectUserV1" ? Actor.Owner : member;

        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(actor, endpoint.Method, endpoint.Path(World.Own), endpoint.Body!(World.Own)));
        await removal!;

        await using var db = Fixture.CreateDbContext();
        var strays = await db.ProjectUsers
            .Where(pu => !db.WorkspaceUsers.Any(wu => wu.WorkspaceId == pu.Project.WorkspaceId && wu.UserId == pu.UserId))
            .Select(pu => pu.UserId)
            .ToListAsync(Ct);
        Assert.Empty(strays);
        Assert.All(await db.Projects.Select(p => p.Users.Any(u => u.RoleName == Role.Owner)).ToListAsync(Ct), Assert.True);
    }

    private async Task WaitUntilBlockedOrDoneAsync(Task task)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        await using var db = Fixture.CreateDbContext();
        await using var connection = new SqlConnection(db.Database.GetConnectionString());
        await connection.OpenAsync(timeout.Token);
        await using var command = new SqlCommand("SELECT COUNT(*) FROM sys.dm_exec_requests WHERE blocking_session_id > 0 AND database_id = DB_ID()", connection);

        while (!task.IsCompleted && (int)(await command.ExecuteScalarAsync(timeout.Token))! == 0)
        {
            await Task.Delay(20, timeout.Token);
        }
    }

    private ApiFactory CreateFactory(params (string Key, string Value)[] settings) =>
        Fixture.CreateFactory(settings: settings.ToDictionary(s => s.Key, s => s.Value));

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, Actor actor, HttpMethod method, string path, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);

        if (actor != Actor.Anonymous)
        {
            request.Headers.Add(TestAuthHandler.SubjectHeader, World.Subject(actor));
        }

        if (actor == Actor.Operator)
        {
            request.Headers.Add(TestAuthHandler.RoleHeader, "Admin");
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await client.SendAsync(request, Ct);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (!File.Exists(Path.Combine(directory.FullName, "Skycamp.slnx")))
        {
            directory = directory.Parent!;
        }

        return directory.FullName;
    }

    // Holds the host in the phase in which ShutdownDelay waits.
    private sealed class StopGate : IHostedLifecycleService
    {
        private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Release() => _gate.TrySetResult();

        public Task StartingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StoppingAsync(CancellationToken cancellationToken) => _gate.Task;

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class ConnectionFailure : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection,
            ConnectionEventData eventData,
            InterceptionResult result,
            CancellationToken cancellationToken = default) => throw new InvalidOperationException("The database is gone.");
    }
}
