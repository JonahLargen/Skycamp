using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.IntegrationTests.Infrastructure;
using System.Net;
using System.Text.Json;
using System.Xml.Linq;

namespace Skycamp.ApiService.IntegrationTests;

public sealed class MyTodosTests(ApiFixture fixture) : ApiTest(fixture)
{
    private string MyTodosUrl => MyTodosUrlOf(World.WorkspaceId);

    [Fact]
    public async Task Todos_of_every_active_project_are_listed_with_their_project()
    {
        var second = await AddProjectAsync("Summit", Actor.Owner);
        await AddTodosAsync(second, Actor.Owner, "'todo'", 1);

        var todos = await GetTodosAsync(MyTodosUrl);

        Assert.Equal(
            [(World.ProjectName, "Owner", World.TodoText), ("Summit", "Owner", "todo")],
            todos.Select(t => (Text(t, "projectName"), Text(t, "projectRoleName"), Text(t, "text"))).Order());
        Assert.All(todos, t => Assert.NotEmpty(Text(t, "version")!));
    }

    [Fact]
    public async Task Todos_of_others_and_of_other_workspaces_are_left_out()
    {
        await ExecuteSqlAsync($"""
            INSERT projectmgmt.WorkspaceUsers (WorkspaceId, UserId, RoleName, JoinedUtc) VALUES ('{World.ForeignWorkspaceId}', 'user-Owner', 'Member', SYSUTCDATETIME());
            INSERT projectmgmt.ProjectUsers (ProjectId, UserId, RoleName, JoinedUtc, IsFavorite) VALUES ('{World.ForeignProjectId}', 'user-Owner', 'Member', SYSUTCDATETIME(), 0);
            UPDATE projectmgmt.Todos SET PrimaryAssigneeId = 'user-Owner' WHERE ProjectId = '{World.ForeignProjectId}';
            """);

        Assert.Equal([World.TodoId], (await GetTodosAsync(MyTodosUrl)).Select(Id));
        Assert.Equal([World.ForeignTodoId], (await GetTodosAsync(MyTodosUrlOf(World.ForeignWorkspaceId))).Select(Id));
        Assert.Empty(await GetTodosAsync(MyTodosUrl, Actor.Admin));
    }

    [Fact]
    public async Task Todos_of_projects_the_caller_left_are_left_out()
    {
        await ExecuteSqlAsync("DELETE projectmgmt.ProjectUsers WHERE UserId = 'user-Owner'");

        Assert.Empty(await GetTodosAsync(MyTodosUrl));
    }

    [Theory]
    [InlineData("", "a,b,c,d,e,f")]
    [InlineData("status=open", "a,c,e")]
    [InlineData("status=COMPLETED", "b,d,f")]
    [InlineData("dueFrom=2031-01-02", "b,c,d,e")]
    [InlineData("dueTo=2031-01-02", "a,b")]
    [InlineData("dueFrom=2031-01-02&dueTo=2031-01-03&status=open", "c")]
    [InlineData("dueTo=9999-12-31", "a,b,c,d,e")]
    public async Task Todos_can_be_filtered_and_come_by_due_date(string filter, string expected)
    {
        await ExecuteSqlAsync($"DELETE projectmgmt.Todos WHERE Id = '{World.TodoId}'");
        await AddTodosAsync(World.ProjectId, Actor.Owner, "CHAR(96 + value)", 6, "value % 2 = 0", "IIF(value = 6, NULL, DATEFROMPARTS(2031, 1, value))");

        Assert.Equal(expected, string.Join(',', (await GetTodosAsync($"{MyTodosUrl}?{filter}")).Select(t => Text(t, "text"))));
    }

    // Dates repeat, so that only the id tells some rows apart.
    [Fact]
    public async Task Pages_join_into_the_whole_list()
    {
        await AddTodosAsync(World.ProjectId, Actor.Owner, "'todo'", 22, "value % 2 = 0", "IIF(value % 4 = 0, NULL, DATEFROMPARTS(2031, 1, 1 + value % 3))");

        var whole = await GetTodosAsync($"{MyTodosUrl}?limit=100");
        var pages = new List<Guid>();
        string? cursor = null;

        do
        {
            var page = await GetJsonAsync(Actor.Owner, $"{MyTodosUrl}?limit=4{(cursor is null ? "" : $"&cursor={cursor}")}");
            pages.AddRange(page.GetProperty("todos").EnumerateArray().Select(Id));
            cursor = page.GetProperty("nextCursor").GetString();
        }
        while (cursor is not null);

        Assert.Equal(23, whole.Count);
        Assert.Equal(whole.Select(Id), pages);
    }

    [Fact]
    public async Task Cursor_fits_neither_another_caller_nor_another_filter()
    {
        await AddTodosAsync(World.ProjectId, Actor.Owner, "'todo'", 5);
        var cursor = (await GetJsonAsync(Actor.Owner, $"{MyTodosUrl}?limit=2")).GetProperty("nextCursor").GetString();

        await AssertProblemAsync(await SendAsync(Actor.Admin, HttpMethod.Get, $"{MyTodosUrl}?cursor={cursor}"), "cursor-invalid");
        await AssertProblemAsync(await SendAsync(Actor.Owner, HttpMethod.Get, $"{MyTodosUrl}?status=open&cursor={cursor}"), "cursor-invalid");
    }

    [Theory]
    [InlineData("limit=0")]
    [InlineData("limit=101")]
    [InlineData("status=9")]
    [InlineData("dueFrom=2031-02-01&dueTo=2031-01-01")]
    public async Task Invalid_parameters_are_rejected(string parameters)
    {
        var response = await SendAsync(Actor.Owner, HttpMethod.Get, $"{MyTodosUrl}?{parameters}");

        await AssertStatusAsync(HttpStatusCode.BadRequest, response);
        await AssertProblemAsync(response, "validation-failed");
    }

    // Reads the plan the server cached for the request. The other todos make a scan the worse choice.
    [Fact]
    public async Task Open_todos_are_read_in_order_from_the_assignee_index()
    {
        await AddManyProjectsAsync(200);
        await ExecuteSqlAsync($"""
            INSERT projectmgmt.Todos (Id, ProjectId, ColumnId, Rank, Text, DueDate, PrimaryAssigneeId, IsCompleted, CreatedUtc, LastUpdatedUtc)
            SELECT NEWID(), c.ProjectId, c.Id, CONCAT('z', REPLACE(NEWID(), '-', '')), 'todo', DATEFROMPARTS(2031, 1, 1 + value % 28),
                IIF(value <= 2, 'user-Owner', 'user-Admin'), 0, SYSUTCDATETIME(), SYSUTCDATETIME()
            FROM projectmgmt.BoardColumns c CROSS JOIN GENERATE_SERIES(1, 100)
            WHERE c.Name = 'Generated';
            UPDATE STATISTICS projectmgmt.Todos WITH FULLSCAN;
            UPDATE STATISTICS projectmgmt.Projects WITH FULLSCAN;
            UPDATE STATISTICS projectmgmt.ProjectUsers WITH FULLSCAN;
            ALTER DATABASE SCOPED CONFIGURATION CLEAR PROCEDURE_CACHE;
            """);

        Assert.Equal(20, (await GetTodosAsync($"{MyTodosUrl}?status=open&dueTo=2031-01-20&limit=20")).Count);

        var operators = (await GetCachedPlanAsync("ProjectRoleName")).Descendants().Where(e => e.Name.LocalName == "RelOp").ToList();
        var onTodos = operators
            .Where(o => o.Elements().SelectMany(e => e.Elements()).Any(e => e.Name.LocalName == "Object" && (string?)e.Attribute("Table") == "[Todos]"))
            .Select(o => ((string)o.Attribute("PhysicalOp")!, (string?)o.Descendants().First(e => e.Name.LocalName == "Object").Attribute("Index")));

        Assert.Contains(("Index Seek", "[IX_Todos_PrimaryAssigneeId_IsCompleted_DueDateSortKey]"), onTodos);
        Assert.DoesNotContain(onTodos, o => o.Item1.Contains("Scan", StringComparison.Ordinal));
        Assert.DoesNotContain(operators, o => ((string)o.Attribute("PhysicalOp")!).Contains("Sort", StringComparison.Ordinal));
    }

    private static string MyTodosUrlOf(Guid workspaceId) => $"/todomanagement/workspaces/{workspaceId}/my-todos";

    private static Guid Id(JsonElement todo) => todo.GetProperty("id").GetGuid();

    private static string? Text(JsonElement todo, string property) => todo.GetProperty(property).GetString();

    private async Task<List<JsonElement>> GetTodosAsync(string path, Actor actor = Actor.Owner) =>
        [.. (await GetJsonAsync(actor, path)).GetProperty("todos").EnumerateArray()];

    private async Task<Guid> AddProjectAsync(string name, Actor owner)
    {
        var response = await SendAsync(owner, HttpMethod.Post, $"{WorkspaceUrl}/projects", new { name });
        await AssertStatusAsync(HttpStatusCode.OK, response);
        await using var db = Fixture.CreateDbContext();

        return await db.Projects.Where(p => p.Name == name).Select(p => p.Id).SingleAsync(Ct);
    }

    private Task AddManyProjectsAsync(int count) => ExecuteSqlAsync($"""
        INSERT projectmgmt.Projects (Id, WorkspaceId, Name, IsAllAccess, CreateUserId, CreatedUtc, LastUpdatedUtc, Progress)
        SELECT NEWID(), '{World.WorkspaceId}', CONCAT('Generated ', value), 0, 'user-Owner', SYSUTCDATETIME(), SYSUTCDATETIME(), 0
        FROM GENERATE_SERIES(1, {count});
        INSERT projectmgmt.ProjectUsers (ProjectId, UserId, RoleName, JoinedUtc, IsFavorite)
        SELECT Id, 'user-Owner', 'Owner', SYSUTCDATETIME(), 0 FROM projectmgmt.Projects WHERE Name LIKE 'Generated %';
        INSERT projectmgmt.BoardColumns (Id, ProjectId, Name, Position, IsDone)
        SELECT NEWID(), Id, 'Generated', 0, 0 FROM projectmgmt.Projects WHERE Name LIKE 'Generated %';
        """);

    // The arguments are SQL over a number that starts at 1.
    private Task AddTodosAsync(Guid projectId, Actor assignee, string text, int count, string isCompleted = "1 = 0", string dueDate = "NULL") => ExecuteSqlAsync($"""
        INSERT projectmgmt.Todos (Id, ProjectId, ColumnId, Rank, Text, DueDate, PrimaryAssigneeId, IsCompleted, CreatedUtc, LastUpdatedUtc)
        SELECT NEWID(), '{projectId}', (SELECT TOP 1 Id FROM projectmgmt.BoardColumns WHERE ProjectId = '{projectId}' AND IsDone = 0),
            CONCAT('z', REPLACE(NEWID(), '-', '')), {text}, {dueDate}, '{World.UserId(assignee)}',
            IIF({isCompleted}, 1, 0), SYSUTCDATETIME(), SYSUTCDATETIME()
        FROM GENERATE_SERIES(1, {count});
        """);

    private async Task<XDocument> GetCachedPlanAsync(string marker)
    {
        await using var db = Fixture.CreateDbContext();
        await using var command = new SqlCommand(
            """
            SELECT TOP 1 p.query_plan FROM sys.dm_exec_query_stats s
            CROSS APPLY sys.dm_exec_sql_text(s.sql_handle) t CROSS APPLY sys.dm_exec_query_plan(s.plan_handle) p
            WHERE t.text LIKE '%' + @marker + '%' AND t.text NOT LIKE '%dm_exec_query_stats%'
            ORDER BY s.last_execution_time DESC
            """,
            (SqlConnection)db.Database.GetDbConnection());
        command.Parameters.AddWithValue("marker", marker);
        await db.Database.OpenConnectionAsync(Ct);

        return XDocument.Parse((string)(await command.ExecuteScalarAsync(Ct))!);
    }
}
