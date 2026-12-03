using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Boards;
using Skycamp.ApiService.Data.ProjectManagement;
using Skycamp.ApiService.IntegrationTests.Infrastructure;
using System.Net;
using System.Text.Json;

namespace Skycamp.ApiService.IntegrationTests;

public sealed class ListingTests(ApiFixture fixture) : ApiTest(fixture)
{
    private static readonly DateTime _start = new(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private string ActivitiesUrl => $"/projectmanagement/projects/{World.ProjectId}/activities";

    [Theory]
    [InlineData("status", "asc")]
    [InlineData("status", "desc")]
    [InlineData("text", "asc")]
    [InlineData("text", "desc")]
    [InlineData("dueDate", "asc")]
    [InlineData("dueDate", "desc")]
    [InlineData("created", "asc")]
    [InlineData("created", "desc")]
    public async Task Pages_of_todos_join_into_the_whole_list(string sort, string order)
    {
        await SeedTodosAsync(23);

        var whole = await GetPageAsync($"{ProjectTodosUrl}?sort={sort}&order={order}&limit=100", "todos");
        var pages = await GetAllAsync($"{ProjectTodosUrl}?sort={sort}&order={order}&limit=4", "todos");

        Assert.Equal(24, whole.Ids.Count);
        Assert.Null(whole.Next);
        Assert.Equal(whole.Ids, pages);
    }

    [Fact]
    public async Task Reversed_order_is_the_exact_opposite()
    {
        await SeedTodosAsync(23);

        foreach (var sort in new[] { "status", "text", "dueDate", "created" })
        {
            var ascending = await GetPageAsync($"{ProjectTodosUrl}?sort={sort}&limit=100", "todos");
            var descending = await GetPageAsync($"{ProjectTodosUrl}?sort={sort}&order=desc&limit=100", "todos");

            Assert.Equal(ascending.Ids, descending.Ids.AsEnumerable().Reverse());
        }
    }

    [Fact]
    public async Task Undated_todos_sort_last()
    {
        await SeedTodosAsync(8);

        var todos = (await GetJsonAsync(Actor.Viewer, $"{ProjectTodosUrl}?sort=dueDate")).GetProperty("todos").EnumerateArray();
        var isUndated = todos.Select(t => t.GetProperty("dueDate").ValueKind == JsonValueKind.Null).ToList();

        Assert.Equal(isUndated.Order(), isUndated);
        Assert.Contains(true, isUndated);
        Assert.Contains(false, isUndated);
    }

    // Offset paging would repeat a row here.
    [Fact]
    public async Task Insert_before_the_cursor_does_not_shift_the_next_page()
    {
        await SeedTodosAsync(6);
        var first = await GetPageAsync($"{ProjectTodosUrl}?sort=text&limit=3", "todos");
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Owner, HttpMethod.Post, ProjectTodosUrl, new { text = "!" }));

        var second = await GetPageAsync($"{ProjectTodosUrl}?sort=text&limit=3&cursor={first.Next}", "todos");

        Assert.Empty(first.Ids.Intersect(second.Ids));
    }

    [Theory]
    [InlineData("status=open", 4)]
    [InlineData("status=completed", 3)]
    [InlineData("status=OPEN&search=todo", 3)]
    [InlineData("search=%20", 7)]
    [InlineData("search=100%25", 1)]
    [InlineData("search=secret", 1)]
    [InlineData("assigneeId=user-Admin", 1)]
    [InlineData("dueFrom=2031-01-01&dueTo=2031-01-31", 3)]
    public async Task Todos_can_be_filtered(string filter, int expected)
    {
        await SeedTodosAsync(6);
        await ExecuteSqlAsync($"""
            WITH Numbered AS (SELECT *, ROW_NUMBER() OVER (ORDER BY CreatedUtc) AS Number FROM projectmgmt.Todos WHERE ProjectId = '{World.ProjectId}' AND Text LIKE 'todo%')
            UPDATE Numbered SET Notes = CASE Number WHEN 1 THEN '100% done' WHEN 2 THEN '100 pages' WHEN 3 THEN 'the Secret' END,
                PrimaryAssigneeId = CASE Number WHEN 1 THEN 'user-Admin' END;
            """);

        Assert.Equal(expected, (await GetAllAsync($"{ProjectTodosUrl}?limit=2&{filter}", "todos")).Count);
    }

    [Theory]
    [InlineData("limit=0")]
    [InlineData("limit=101")]
    [InlineData("sort=colour")]
    [InlineData("sort=9")]
    [InlineData("order=9")]
    [InlineData("status=9")]
    [InlineData("dueFrom=2031-02-01&dueTo=2031-01-01")]
    [InlineData("dueFrom=yesterday")]
    [InlineData("search=aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task Invalid_todo_parameters_are_rejected(string parameters)
    {
        var response = await SendAsync(Actor.Viewer, HttpMethod.Get, $"{ProjectTodosUrl}?{parameters}");

        await AssertStatusAsync(HttpStatusCode.BadRequest, response);
        await AssertProblemAsync(response, "validation-failed");
    }

    [Fact]
    public async Task Pages_of_activities_join_into_the_whole_list()
    {
        await SeedActivitiesAsync(23);

        var whole = await GetPageAsync($"{ActivitiesUrl}?limit=100", "activities");
        var pages = await GetAllAsync($"{ActivitiesUrl}?limit=4", "activities");

        Assert.Equal(24, whole.Ids.Count);
        Assert.Equal(whole.Ids, pages);
    }

    [Theory]
    [InlineData("")]
    [InlineData("nonsense")]
    [InlineData("changed")]
    [InlineData("long")]
    public async Task Tampered_cursor_is_rejected(string kind)
    {
        await SeedActivitiesAsync(5);
        var cursor = (await GetPageAsync($"{ActivitiesUrl}?limit=2", "activities")).Next!;
        var tampered = kind switch
        {
            "changed" => cursor[..^5] + (cursor[^5] == 'A' ? 'B' : 'A') + cursor[^4..],
            "long" => new string('A', 5000),
            _ => kind
        };

        var response = await SendAsync(Actor.Viewer, HttpMethod.Get, $"{ActivitiesUrl}?limit=2&cursor={tampered}");

        await AssertStatusAsync(HttpStatusCode.BadRequest, response);
        await AssertProblemAsync(response, "cursor-invalid");
    }

    [Theory]
    [InlineData("sort=text&order=desc")]
    [InlineData("sort=created")]
    [InlineData("sort=text&search=todo")]
    public async Task Cursor_does_not_fit_another_order_or_filter(string parameters)
    {
        await SeedTodosAsync(6);
        var cursor = (await GetPageAsync($"{ProjectTodosUrl}?sort=text&limit=2", "todos")).Next!;

        var response = await SendAsync(Actor.Viewer, HttpMethod.Get, $"{ProjectTodosUrl}?{parameters}&cursor={cursor}");

        await AssertStatusAsync(HttpStatusCode.BadRequest, response);
        await AssertProblemAsync(response, "cursor-invalid");
    }

    [Fact]
    public async Task Cursor_neither_fits_another_project_nor_grants_access()
    {
        await SeedTodosAsync(6);
        var cursor = (await GetPageAsync($"{ProjectTodosUrl}?limit=2", "todos")).Next!;

        await AssertStatusAsync(HttpStatusCode.NotFound, await SendAsync(Actor.Outsider, HttpMethod.Get, $"{ProjectTodosUrl}?cursor={cursor}"));
        await AssertProblemAsync(
            await SendAsync(Actor.Outsider, HttpMethod.Get, $"/todomanagement/projects/{World.ForeignProjectId}/todos?cursor={cursor}"),
            "cursor-invalid");
    }

    // Another process has only the key ring in the database to go by.
    [Fact]
    public async Task Cursor_of_one_host_works_on_another()
    {
        await SeedTodosAsync(6);
        var cursor = (await GetPageAsync($"{ProjectTodosUrl}?limit=2", "todos")).Next!;
        await using var other = Fixture.CreateFactory();
        using var client = other.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{ProjectTodosUrl}/v1?limit=2&cursor={cursor}");
        request.Headers.Add(TestAuthHandler.SubjectHeader, World.Subject(Actor.Viewer));

        await AssertStatusAsync(HttpStatusCode.OK, await client.SendAsync(request, Ct));
    }

    [Theory]
    [InlineData("", "Base camp,Alpha,Last season")]
    [InlineData("sort=name", "Alpha,Base camp,Last season")]
    [InlineData("sort=name&order=desc", "Last season,Base camp,Alpha")]
    [InlineData("sort=endDate", "Base camp,Alpha,Last season")]
    [InlineData("status=active&sort=name", "Alpha,Base camp")]
    [InlineData("status=archived", "Last season")]
    [InlineData("isFavorite=true", "Base camp")]
    [InlineData("search=BASE", "Base camp")]
    [InlineData("search=summit", "Alpha")]
    [InlineData("search=_", "")]
    public async Task Projects_can_be_filtered_and_sorted(string parameters, string expected)
    {
        await using (var db = Fixture.CreateDbContext())
        {
            var alpha = new Project
            {
                WorkspaceId = World.WorkspaceId,
                Name = "Alpha",
                Description = "To the summit",
                CreateUserId = World.UserId(Actor.Owner),
                EndDate = new DateOnly(2031, 1, 1)
            };
            db.Add(alpha);
            db.Add(new ProjectUser { Project = alpha, UserId = World.UserId(Actor.Owner), RoleName = Role.Owner });
            await db.SaveChangesAsync(Ct);
            await db.Projects.Where(p => p.Id == World.ProjectId).ExecuteUpdateAsync(s => s.SetProperty(p => p.EndDate, new DateOnly(2030, 1, 1)), Ct);
            await db.ProjectUsers.Where(u => u.ProjectId == World.ProjectId).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsFavorite, true), Ct);
        }

        var projects = (await GetJsonAsync(Actor.Owner, $"{WorkspaceUrl}/projects?{parameters}")).GetProperty("projects").EnumerateArray();

        Assert.Equal(expected, string.Join(',', projects.Select(p => p.GetProperty("name").GetString())));
    }

    [Theory]
    [InlineData("sort=colour")]
    [InlineData("sort=9")]
    [InlineData("status=9")]
    [InlineData("order=desc")]
    public async Task Invalid_project_parameters_are_rejected(string parameters)
    {
        var response = await SendAsync(Actor.Owner, HttpMethod.Get, $"{WorkspaceUrl}/projects?{parameters}");

        await AssertStatusAsync(HttpStatusCode.BadRequest, response);
        await AssertProblemAsync(response, "validation-failed");
    }

    [Theory]
    [InlineData("")]
    [InlineData("sort=name")]
    [InlineData("sort=name&order=desc")]
    [InlineData("sort=created")]
    [InlineData("sort=lastUpdated&order=desc")]
    [InlineData("sort=endDate")]
    [InlineData("sort=endDate&order=desc")]
    [InlineData("status=active&search=project")]
    public async Task Pages_of_projects_join_into_the_whole_list(string parameters)
    {
        await SeedProjectsAsync(17, Actor.Viewer);

        var whole = await GetPageAsync($"{WorkspaceUrl}/projects?{parameters}", "projects");
        var pages = await GetAllAsync($"{WorkspaceUrl}/projects?{parameters}&limit=3", "projects");

        Assert.InRange(whole.Ids.Count, 10, 19);
        Assert.Null(whole.Next);
        Assert.Equal(whole.Ids, pages);
    }

    [Fact]
    public async Task Pages_of_all_access_projects_join_into_the_whole_list()
    {
        await SeedProjectsAsync(8, Actor.Owner);

        var whole = await GetPageAsync($"{WorkspaceUrl}/all-access-projects?limit=100", "projects");
        var pages = await GetAllAsync($"{WorkspaceUrl}/all-access-projects?limit=3", "projects");

        Assert.Equal(8, whole.Ids.Count);
        Assert.Equal(whole.Ids, pages);
    }

    [Fact]
    public async Task Pages_of_workspaces_join_into_the_whole_list()
    {
        await using (var db = Fixture.CreateDbContext())
        {
            db.AddRange(Enumerable.Range(0, 8).Select(i => new WorkspaceUser
            {
                Workspace = new Workspace { Name = $"Workspace {i / 3}", CreateUserId = World.UserId(Actor.Owner) },
                UserId = World.UserId(Actor.Viewer),
                RoleName = Role.Viewer
            }));
            await db.SaveChangesAsync(Ct);
        }

        var whole = await GetPageAsync("/projectmanagement/workspaces?limit=100", "workspaces");
        var pages = await GetAllAsync("/projectmanagement/workspaces?limit=3", "workspaces");

        Assert.Equal(9, whole.Ids.Count);
        Assert.Equal(whole.Ids, pages);
    }

    [Theory]
    [InlineData("projects")]
    [InlineData("all-access-projects")]
    [InlineData("")]
    public async Task Invalid_limit_or_cursor_of_a_listing_is_rejected(string listing)
    {
        var path = listing == "" ? "/projectmanagement/workspaces" : $"{WorkspaceUrl}/{listing}";

        await AssertProblemAsync(await SendAsync(Actor.Owner, HttpMethod.Get, $"{path}?limit=101"), "validation-failed");
        await AssertProblemAsync(await SendAsync(Actor.Owner, HttpMethod.Get, $"{path}?cursor=nonsense"), "cursor-invalid");
    }

    [Fact]
    public async Task Project_cursor_fits_neither_another_caller_nor_another_order()
    {
        await SeedProjectsAsync(4, Actor.Viewer);
        var cursor = (await GetPageAsync($"{WorkspaceUrl}/projects?limit=2", "projects")).Next;

        await AssertProblemAsync(await SendAsync(Actor.Owner, HttpMethod.Get, $"{WorkspaceUrl}/projects?cursor={cursor}"), "cursor-invalid");
        await AssertProblemAsync(await SendAsync(Actor.Viewer, HttpMethod.Get, $"{WorkspaceUrl}/projects?sort=name&cursor={cursor}"), "cursor-invalid");
    }

    private async Task<List<Guid>> GetAllAsync(string path, string list)
    {
        var ids = new List<Guid>();
        string? cursor = null;

        do
        {
            var page = await GetPageAsync(cursor is null ? path : $"{path}&cursor={cursor}", list);
            ids.AddRange(page.Ids);
            cursor = page.Next;
        }
        while (cursor is not null);

        return ids;
    }

    private async Task<(List<Guid> Ids, string? Next)> GetPageAsync(string path, string list)
    {
        var json = await GetJsonAsync(Actor.Viewer, path);

        return ([.. json.GetProperty(list).EnumerateArray().Select(i => i.GetProperty("id").GetGuid())], json.GetProperty("nextCursor").GetString());
    }

    // Texts, dates and timestamps repeat, so that only the id tells some rows apart.
    private async Task SeedTodosAsync(int count)
    {
        await using var db = Fixture.CreateDbContext();

        var ranks = Rank.Spread(count, avoid: Rank.Between(null, null));

        db.AddRange(Enumerable.Range(0, count).Select(i => new Todo
        {
            ProjectId = World.ProjectId,
            ColumnId = i % 2 == 0 ? World.DoneColumnId : World.ColumnId,
            Rank = ranks[i],
            Text = $"todo {i % 3}",
            IsCompleted = i % 2 == 0,
            DueDate = i % 2 == 0 ? new DateOnly(2031, 1, 1 + (i % 5)) : null,
            CreatedUtc = _start.AddMinutes(i / 2),
            CreateUserId = World.UserId(Actor.Owner)
        }));

        await db.SaveChangesAsync(Ct);
    }

    private async Task SeedProjectsAsync(int count, Actor member)
    {
        await using var db = Fixture.CreateDbContext();

        db.AddRange(Enumerable.Range(0, count).Select(i => new ProjectUser
        {
            Project = new Project
            {
                WorkspaceId = World.WorkspaceId,
                Name = $"Project {i % 4}",
                IsAllAccess = true,
                CreateUserId = World.UserId(Actor.Owner),
                CreatedUtc = _start.AddMinutes(i / 3),
                LastUpdatedUtc = _start.AddMinutes(-i / 3),
                ArchivedUtc = i % 5 == 0 ? _start : null,
                EndDate = i % 3 == 0 ? null : new DateOnly(2031, 1, 1 + (i % 4))
            },
            UserId = World.UserId(member),
            RoleName = Role.Viewer,
            IsFavorite = i % 3 == 0
        }));

        await db.SaveChangesAsync(Ct);
    }

    private async Task SeedActivitiesAsync(int count)
    {
        await using var db = Fixture.CreateDbContext();

        db.AddRange(Enumerable.Range(0, count).Select(i => new ProjectActivity
        {
            ProjectId = World.ProjectId,
            ActivityType = "TodoCreated",
            Message = "created a todo",
            OccurredUtc = _start.AddMinutes(i / 4)
        }));

        await db.SaveChangesAsync(Ct);
    }
}
