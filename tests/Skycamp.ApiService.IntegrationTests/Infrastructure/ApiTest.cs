using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Data.Messaging;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Skycamp.ApiService.IntegrationTests.Infrastructure;

public abstract class ApiTest(ApiFixture fixture) : IAsyncLifetime
{
    private HttpClient _client = null!;

    protected ApiFixture Fixture => fixture;

    protected World World { get; private set; } = null!;

    protected static CancellationToken Ct => TestContext.Current.CancellationToken;

    protected string WorkspaceUrl => $"/projectmanagement/workspaces/{World.WorkspaceId}";

    protected string ProjectUrl => $"{WorkspaceUrl}/projects/{World.ProjectId}";

    protected string ProjectTodosUrl => $"/todomanagement/projects/{World.ProjectId}/todos";

    protected string TodoUrl => $"/todomanagement/todos/{World.TodoId}";

    public async ValueTask InitializeAsync()
    {
        _client = fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        await ResetAsync();
    }

    protected async Task ResetAsync()
    {
        await fixture.ResetAsync();

        await using var db = fixture.CreateDbContext();
        World = await World.SeedAsync(db, Ct);
    }

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        GC.SuppressFinalize(this);

        return ValueTask.CompletedTask;
    }

    // Paths are written without the version suffix that every endpoint shares. Writes accept any version of the
    // resource unless the test names one.
    protected async Task<HttpResponseMessage> SendAsync(
        Actor actor, HttpMethod method, string path, object? body = null, params (string Name, string? Value)[] headers)
    {
        var parts = path.Split('?', 2);
        using var request = new HttpRequestMessage(method, $"{parts[0]}/v1{(parts.Length == 2 ? $"?{parts[1]}" : "")}");

        if (actor != Actor.Anonymous)
        {
            request.Headers.Add(TestAuthHandler.SubjectHeader, World.Subject(actor));
        }

        if (actor == Actor.Operator)
        {
            request.Headers.Add(TestAuthHandler.RoleHeader, "user-sync");
        }

        if (method != HttpMethod.Get && headers.All(h => h.Name != "If-Match"))
        {
            request.Headers.Add("If-Match", "*");
        }

        foreach (var (name, value) in headers.Where(h => h.Value is not null))
        {
            request.Headers.TryAddWithoutValidation(name, value);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await _client.SendAsync(request, Ct);
    }

    protected async Task<JsonElement> GetJsonAsync(Actor actor, string path)
    {
        var response = await SendAsync(actor, HttpMethod.Get, path);
        await AssertStatusAsync(HttpStatusCode.OK, response);

        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    protected static async Task AssertStatusAsync(HttpStatusCode expected, HttpResponseMessage response)
    {
        if (expected != response.StatusCode)
        {
            Assert.Fail($"Expected {(int)expected} but got {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(Ct)}");
        }
    }

    protected static async Task<JsonElement> AssertProblemAsync(HttpResponseMessage response, string? code = null)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var actualCode = problem.GetProperty("code").GetString();

        Assert.Equal((int)response.StatusCode, problem.GetProperty("status").GetInt32());
        Assert.Equal($"urn:skycamp:error:{actualCode}", problem.GetProperty("type").GetString());
        Assert.NotEmpty(problem.GetProperty("title").GetString()!);
        Assert.NotEmpty(problem.GetProperty("traceId").GetString()!);
        Assert.Equal(code ?? actualCode, actualCode);

        return problem;
    }

    protected async Task<Dictionary<string, string>> GetWorkspaceRolesAsync(Guid workspaceId)
    {
        await using var db = fixture.CreateDbContext();

        return await db.WorkspaceUsers.Where(u => u.WorkspaceId == workspaceId).ToDictionaryAsync(u => u.UserId, u => u.RoleName.ToString(), Ct);
    }

    protected async Task<Dictionary<string, string>> GetProjectRolesAsync(Guid projectId)
    {
        await using var db = fixture.CreateDbContext();

        return await db.ProjectUsers.Where(u => u.ProjectId == projectId).ToDictionaryAsync(u => u.UserId, u => u.RoleName.ToString(), Ct);
    }

    protected async Task<List<OutboxMessage>> GetOutboxAsync()
    {
        await using var db = fixture.CreateDbContext();

        return await db.OutboxMessages.AsNoTracking().ToListAsync(Ct);
    }

    protected async Task ExecuteSqlAsync(string sql)
    {
        await using var db = fixture.CreateDbContext();
        await using var command = new SqlCommand(sql, (SqlConnection)db.Database.GetDbConnection());
        await db.Database.OpenConnectionAsync(Ct);
        await command.ExecuteNonQueryAsync(Ct);
    }

    protected async Task WaitUntilBlockedOrDoneAsync(Task task)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        await using var db = fixture.CreateDbContext();
        await using var connection = new SqlConnection(db.Database.GetConnectionString());
        await connection.OpenAsync(timeout.Token);
        await using var command = new SqlCommand("SELECT COUNT(*) FROM sys.dm_exec_requests WHERE blocking_session_id > 0 AND database_id = DB_ID()", connection);

        while (!task.IsCompleted && (int)(await command.ExecuteScalarAsync(timeout.Token))! == 0)
        {
            await Task.Delay(20, timeout.Token);
        }
    }

    // A checksum over every application table, used to show that a rejected request changed nothing.
    protected async Task<string> GetDatabaseStateAsync()
    {
        const string sql = """
            DECLARE @sql nvarchar(max);
            SELECT @sql = STRING_AGG(CAST(
                'SELECT ''' + s.name + '.' + t.name + ':'' + CONCAT(COUNT(*), '':'', CHECKSUM_AGG(BINARY_CHECKSUM(*))) AS State FROM '
                + QUOTENAME(s.name) + '.' + QUOTENAME(t.name) AS nvarchar(max)), ' UNION ALL ')
            FROM sys.tables t JOIN sys.schemas s ON s.schema_id = t.schema_id
            WHERE s.name <> 'HangFire';
            SET @sql = 'SELECT STRING_AGG(State, '';'') WITHIN GROUP (ORDER BY State) FROM (' + @sql + ') x';
            EXEC sp_executesql @sql;
            """;

        await using var db = fixture.CreateDbContext();
        await using var command = new SqlCommand(sql, (SqlConnection)db.Database.GetDbConnection());
        await db.Database.OpenConnectionAsync(Ct);

        return (string)(await command.ExecuteScalarAsync(Ct))!;
    }
}
