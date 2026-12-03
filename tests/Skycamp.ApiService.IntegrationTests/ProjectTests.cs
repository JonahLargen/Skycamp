using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Data.ProjectManagement;
using Skycamp.ApiService.IntegrationTests.Infrastructure;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Skycamp.ApiService.IntegrationTests;

public sealed class ProjectTests(ApiFixture fixture) : ApiTest(fixture)
{
    public static TheoryData<string> VersionedWrites() =>
    [
        "UpdateProjectV1", "UpdateProjectDatesV1", "DeleteProjectDatesV1", "UpdateProjectProgressV1", "ArchiveProjectV1", "UnarchiveProjectV1",
        "DeleteProjectV1", "DeleteWorkspaceV1"
    ];

    [Fact]
    public async Task Creator_becomes_owner()
    {
        var response = await SendAsync(Actor.Member, HttpMethod.Post, $"{WorkspaceUrl}/projects", new { name = "Summit" });
        await AssertStatusAsync(HttpStatusCode.OK, response);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();

        var roles = await GetProjectRolesAsync(id);

        Assert.Equal("Owner", Assert.Contains(World.UserId(Actor.Member), (IDictionary<string, string>)roles));
        Assert.Single(roles);
    }

    [Theory]
    [InlineData(Actor.Viewer, 2)]
    [InlineData(Actor.Colleague, 0)]
    public async Task List_contains_only_own_projects(Actor actor, int expected)
    {
        var projects = (await GetJsonAsync(actor, $"{WorkspaceUrl}/projects")).GetProperty("projects");

        Assert.Equal(expected, projects.GetArrayLength());
    }

    [Fact]
    public async Task Details_include_the_callers_role_and_members()
    {
        var project = await GetJsonAsync(Actor.Viewer, ProjectUrl);

        Assert.Equal("Viewer", project.GetProperty("roleName").GetString());
        Assert.Equal(4, project.GetProperty("users").GetArrayLength());
    }

    [Fact]
    public async Task Updates_are_persisted()
    {
        await SendOkAsync(Actor.Admin, HttpMethod.Put, ProjectUrl, new { name = " Renamed ", description = "Text", isAllAccess = false });
        await SendOkAsync(Actor.Admin, HttpMethod.Post, $"{ProjectUrl}/updatedates", new { startDate = "2030-01-01", endDate = "2030-01-01" });
        await SendOkAsync(Actor.Admin, HttpMethod.Post, $"{ProjectUrl}/updateprogress", new { progress = 0.25m });

        var project = await GetProjectAsync();

        Assert.Equal("Renamed", project.Name);
        Assert.Equal("Text", project.Description);
        Assert.False(project.IsAllAccess);
        Assert.Equal(new DateOnly(2030, 1, 1), project.StartDate);
        Assert.Equal(new DateOnly(2030, 1, 1), project.EndDate);
        Assert.Equal(0.25m, project.Progress);

        await SendOkAsync(Actor.Admin, HttpMethod.Post, $"{ProjectUrl}/deletedates", new { });

        project = await GetProjectAsync();

        Assert.Null(project.StartDate);
        Assert.Null(project.EndDate);
    }

    [Fact]
    public async Task Archive_and_unarchive_round_trip()
    {
        await SendOkAsync(Actor.Owner, HttpMethod.Post, $"{ProjectUrl}/archive");
        Assert.NotNull((await GetProjectAsync()).ArchivedUtc);

        await SendOkAsync(Actor.Owner, HttpMethod.Post, $"{ProjectUrl}/unarchive");
        Assert.Null((await GetProjectAsync()).ArchivedUtc);

        await AssertStatusAsync(HttpStatusCode.BadRequest, await SendAsync(Actor.Owner, HttpMethod.Post, $"{ProjectUrl}/unarchive"));
    }

    [Fact]
    public async Task Favorite_is_per_user()
    {
        await SendOkAsync(Actor.Viewer, HttpMethod.Post, $"{ProjectUrl}/toggle-favorite");

        Assert.True(await IsFavoriteAsync(Actor.Viewer));
        Assert.False(await IsFavoriteAsync(Actor.Owner));

        await SendOkAsync(Actor.Viewer, HttpMethod.Post, $"{ProjectUrl}/toggle-favorite");

        Assert.False(await IsFavoriteAsync(Actor.Viewer));
    }

    [Fact]
    public async Task Delete_cascades_to_everything_in_the_project_and_nothing_else()
    {
        await SendOkAsync(Actor.Owner, HttpMethod.Delete, ProjectUrl);

        await using var db = Fixture.CreateDbContext();
        Guid[] remaining = [.. new[] { World.ArchivedProjectId, World.ForeignProjectId }.Order()];

        Assert.Equal(remaining, (await db.Projects.Select(p => p.Id).ToListAsync(Ct)).Order());
        Assert.Equal(remaining, (await db.Todos.Select(t => t.ProjectId).ToListAsync(Ct)).Order());
        Assert.Equal(remaining, (await db.ProjectActivities.Select(a => a.ProjectId).ToListAsync(Ct)).Order());
        Assert.Equal(remaining, (await db.ProjectUsers.Select(u => u.ProjectId).Distinct().ToListAsync(Ct)).Order());
        Assert.Equal(5, (await GetWorkspaceRolesAsync(World.WorkspaceId)).Count);
    }

    [Fact]
    public async Task Delete_does_not_read_the_todos()
    {
        await SendOkAsync(Actor.Owner, HttpMethod.Delete, ProjectUrl);

        Assert.NotEmpty(Fixture.Factory.Recorder.Statements);
        Assert.DoesNotContain(Fixture.Factory.Recorder.Statements, s => s.Contains("[projectmgmt].[Todos]", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Delete_waits_for_a_todo_that_is_being_added_and_takes_it_along()
    {
        await using var db = Fixture.CreateDbContext();
        await using var transaction = await db.Database.BeginTransactionAsync(Ct);
        db.Todos.Add(new Todo
        {
            ProjectId = World.ProjectId,
            ColumnId = World.OtherColumnId,
            Rank = "z",
            Text = "Just in time",
            CreateUserId = World.UserId(Actor.Owner)
        });
        await db.SaveChangesAsync(Ct);

        var deletion = SendAsync(Actor.Owner, HttpMethod.Delete, ProjectUrl);
        await WaitUntilBlockedOrDoneAsync(deletion);
        await transaction.CommitAsync(Ct);

        await AssertStatusAsync(HttpStatusCode.OK, await deletion);
        Assert.False(await db.Todos.AnyAsync(t => t.ProjectId == World.ProjectId, Ct));
    }

    [Theory]
    [MemberData(nameof(VersionedWrites))]
    public async Task Concurrent_change_is_a_conflict(string endpointName)
    {
        var endpoint = EndpointCatalog.All[endpointName];
        Fixture.Factory.Interference.BeforeNextSave("UPDATE projectmgmt.Projects SET Description = 'Written by someone else'");

        var response = await SendAsync(Actor.Owner, endpoint.Method, endpoint.Path(World.Own), endpoint.Body?.Invoke(World.Own));

        await AssertStatusAsync(HttpStatusCode.Conflict, response);
        Assert.False(Fixture.Factory.Interference.IsPending);
        Assert.Equal("Written by someone else", (await GetProjectAsync()).Description);
    }

    [Fact]
    public async Task Join_adds_the_caller_as_viewer()
    {
        var joinable = (await GetJsonAsync(Actor.Colleague, $"{WorkspaceUrl}/all-access-projects")).GetProperty("projects");
        Assert.Contains(joinable.EnumerateArray(), p => p.GetProperty("id").GetGuid() == World.ProjectId);

        await SendOkAsync(Actor.Colleague, HttpMethod.Post, $"{ProjectUrl}/join", new { });

        Assert.Equal("Viewer", (await GetProjectRolesAsync(World.ProjectId))[World.UserId(Actor.Colleague)]);

        joinable = (await GetJsonAsync(Actor.Colleague, $"{WorkspaceUrl}/all-access-projects")).GetProperty("projects");
        Assert.DoesNotContain(joinable.EnumerateArray(), p => p.GetProperty("id").GetGuid() == World.ProjectId);
    }

    [Fact]
    public async Task Restricted_project_cannot_be_joined_or_discovered()
    {
        await ExecuteSqlAsync("UPDATE projectmgmt.Projects SET IsAllAccess = 0");

        await AssertStatusAsync(HttpStatusCode.NotFound, await SendAsync(Actor.Colleague, HttpMethod.Post, $"{ProjectUrl}/join", new { }));

        var joinable = (await GetJsonAsync(Actor.Colleague, $"{WorkspaceUrl}/all-access-projects")).GetProperty("projects");
        Assert.Equal(0, joinable.GetArrayLength());
        Assert.DoesNotContain(World.UserId(Actor.Colleague), await GetProjectRolesAsync(World.ProjectId));
    }

    [Fact]
    public async Task Added_user_gets_the_requested_role()
    {
        await AssertStatusAsync(HttpStatusCode.OK, await AddAsync(Actor.Admin, Actor.Colleague, "Member"));

        Assert.Equal("Member", (await GetProjectRolesAsync(World.ProjectId))[World.UserId(Actor.Colleague)]);
    }

    [Theory]
    [InlineData(Actor.Viewer, HttpStatusCode.Conflict)]
    [InlineData(Actor.Outsider, HttpStatusCode.BadRequest)]
    public async Task Only_workspace_members_outside_the_project_can_be_added(Actor target, HttpStatusCode expected)
    {
        var before = await GetDatabaseStateAsync();

        await AssertStatusAsync(expected, await AddAsync(Actor.Owner, target, "Member"));

        Assert.Equal(before, await GetDatabaseStateAsync());
    }

    [Theory]
    [InlineData("AddProjectUserV1")]
    [InlineData("JoinAllAccessProjectV1")]
    public async Task User_added_by_a_competing_request_is_a_conflict(string endpointName)
    {
        var endpoint = EndpointCatalog.All[endpointName];
        Fixture.Factory.Interference.BeforeNextSave($"""
            INSERT projectmgmt.ProjectUsers (ProjectId, UserId, RoleName, JoinedUtc, IsFavorite)
            VALUES ('{World.ProjectId}', '{World.UserId(Actor.Colleague)}', 'Admin', SYSUTCDATETIME(), 0)
            """);

        var response = await SendAsync(endpoint.Allowed[0], endpoint.Method, endpoint.Path(World.Own), endpoint.Body!(World.Own));

        await AssertStatusAsync(HttpStatusCode.Conflict, response);
        await AssertProblemAsync(response, "already-exists");
        Assert.Equal("Admin", (await GetProjectRolesAsync(World.ProjectId))[World.UserId(Actor.Colleague)]);
    }

    [Fact]
    public async Task Changing_or_removing_a_non_member_is_not_found()
    {
        await AssertStatusAsync(HttpStatusCode.NotFound, await ChangeRoleAsync(Actor.Owner, Actor.Colleague, "Viewer"));
        await AssertStatusAsync(HttpStatusCode.NotFound, await RemoveAsync(Actor.Owner, Actor.Colleague));
    }

    [Fact]
    public async Task Admin_cannot_act_on_owners_or_create_them()
    {
        var before = await GetDatabaseStateAsync();

        await AssertStatusAsync(HttpStatusCode.Forbidden, await ChangeRoleAsync(Actor.Admin, Actor.Owner, "Viewer"));
        await AssertStatusAsync(HttpStatusCode.Forbidden, await ChangeRoleAsync(Actor.Admin, Actor.Viewer, "Owner"));
        await AssertStatusAsync(HttpStatusCode.Forbidden, await ChangeRoleAsync(Actor.Admin, Actor.Admin, "Owner"));
        await AssertStatusAsync(HttpStatusCode.Forbidden, await AddAsync(Actor.Admin, Actor.Colleague, "Owner"));
        await AssertStatusAsync(HttpStatusCode.Forbidden, await RemoveAsync(Actor.Admin, Actor.Owner));

        Assert.Equal(before, await GetDatabaseStateAsync());
    }

    [Fact]
    public async Task Removed_user_loses_access()
    {
        await AssertStatusAsync(HttpStatusCode.OK, await RemoveAsync(Actor.Admin, Actor.Member));

        await AssertStatusAsync(HttpStatusCode.Forbidden, await SendAsync(Actor.Member, HttpMethod.Get, ProjectUrl));
        Assert.Contains(World.UserId(Actor.Member), await GetWorkspaceRolesAsync(World.WorkspaceId));
    }

    [Fact]
    public async Task Last_owner_cannot_be_demoted_or_removed()
    {
        var before = await GetDatabaseStateAsync();

        await AssertStatusAsync(HttpStatusCode.Conflict, await ChangeRoleAsync(Actor.Owner, Actor.Owner, "Admin"));
        await AssertStatusAsync(HttpStatusCode.Conflict, await RemoveAsync(Actor.Owner, Actor.Owner));
        await AssertStatusAsync(HttpStatusCode.OK, await ChangeRoleAsync(Actor.Owner, Actor.Owner, "Owner"));

        Assert.Equal(before, await GetDatabaseStateAsync());
    }

    [Fact]
    public async Task Owner_can_leave_once_there_is_another()
    {
        await AssertStatusAsync(HttpStatusCode.OK, await ChangeRoleAsync(Actor.Owner, Actor.Admin, "Owner"));
        await AssertStatusAsync(HttpStatusCode.OK, await RemoveAsync(Actor.Owner, Actor.Owner));

        await AssertStatusAsync(HttpStatusCode.Conflict, await RemoveAsync(Actor.Admin, Actor.Admin));
    }

    [Fact]
    public async Task Owners_leaving_at_the_same_time_leave_one_behind()
    {
        for (var i = 0; i < 10; i++)
        {
            await ExecuteSqlAsync($"UPDATE projectmgmt.ProjectUsers SET RoleName = 'Owner' WHERE UserId IN ('{World.UserId(Actor.Owner)}', '{World.UserId(Actor.Admin)}')");

            var responses = await Task.WhenAll(
                ChangeRoleAsync(Actor.Owner, Actor.Owner, "Viewer"),
                ChangeRoleAsync(Actor.Admin, Actor.Admin, "Viewer"));

            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], responses.Select(r => r.StatusCode).Order());
            Assert.Contains("Owner", (await GetProjectRolesAsync(World.ProjectId)).Values);
        }
    }

    private async Task SendOkAsync(Actor actor, HttpMethod method, string path, object? body = null) =>
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(actor, method, path, body));

    private Task<HttpResponseMessage> AddAsync(Actor actor, Actor target, string role) =>
        SendAsync(actor, HttpMethod.Post, $"{ProjectUrl}/users", new { userId = World.UserId(target), roleName = role });

    private Task<HttpResponseMessage> ChangeRoleAsync(Actor actor, Actor target, string role) =>
        SendAsync(actor, HttpMethod.Put, $"{ProjectUrl}/users/{World.UserId(target)}", new { roleName = role });

    private Task<HttpResponseMessage> RemoveAsync(Actor actor, Actor target) =>
        SendAsync(actor, HttpMethod.Delete, $"{ProjectUrl}/users/{World.UserId(target)}");

    private async Task<Project> GetProjectAsync()
    {
        await using var db = Fixture.CreateDbContext();

        return await db.Projects.SingleAsync(p => p.Id == World.ProjectId, Ct);
    }

    private async Task<bool> IsFavoriteAsync(Actor actor)
    {
        var projects = (await GetJsonAsync(actor, $"{WorkspaceUrl}/projects")).GetProperty("projects");

        return projects.EnumerateArray().Single(p => p.GetProperty("id").GetGuid() == World.ProjectId).GetProperty("isFavorite").GetBoolean();
    }
}
