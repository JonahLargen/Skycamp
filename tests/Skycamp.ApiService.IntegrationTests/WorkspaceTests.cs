using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Data.ProjectManagement;
using Skycamp.ApiService.IntegrationTests.Infrastructure;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Skycamp.ApiService.IntegrationTests;

public sealed class WorkspaceTests(ApiFixture fixture) : ApiTest(fixture)
{
    [Fact]
    public async Task Creator_becomes_owner()
    {
        var response = await SendAsync(Actor.Viewer, HttpMethod.Post, "/projectmanagement/workspaces", new { name = " Solo " });
        await AssertStatusAsync(HttpStatusCode.OK, response);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();

        var workspaces = (await GetJsonAsync(Actor.Viewer, "/projectmanagement/workspaces")).GetProperty("workspaces");
        var created = Assert.Single(workspaces.EnumerateArray(), w => w.GetProperty("id").GetGuid() == id);

        Assert.Equal("Solo", created.GetProperty("name").GetString());
        Assert.Equal("Owner", created.GetProperty("roleName").GetString());
        Assert.Equal(1, created.GetProperty("memberCount").GetInt32());
    }

    [Theory]
    [InlineData(Actor.Viewer, 1, 5)]
    [InlineData(Actor.Outsider, 1, 1)]
    [InlineData(Actor.Operator, 0, 0)]
    public async Task List_contains_only_own_workspaces(Actor actor, int expectedCount, int expectedMembers)
    {
        var workspaces = (await GetJsonAsync(actor, "/projectmanagement/workspaces")).GetProperty("workspaces");

        Assert.Equal(expectedCount, workspaces.GetArrayLength());
        Assert.All(workspaces.EnumerateArray(), w => Assert.Equal(expectedMembers, w.GetProperty("memberCount").GetInt32()));
    }

    [Fact]
    public async Task Update_changes_name_and_description()
    {
        var response = await SendAsync(Actor.Admin, HttpMethod.Put, WorkspaceUrl, new { name = " Renamed ", description = " New " });
        await AssertStatusAsync(HttpStatusCode.OK, response);

        await using var db = Fixture.CreateDbContext();
        var workspace = await db.Workspaces.SingleAsync(w => w.Id == World.WorkspaceId, Ct);

        Assert.Equal("Renamed", workspace.Name);
        Assert.Equal("New", workspace.Description);
    }

    [Fact]
    public async Task Delete_cascades_to_everything_in_the_workspace_and_nothing_else()
    {
        var response = await SendAsync(Actor.Owner, HttpMethod.Delete, WorkspaceUrl);
        await AssertStatusAsync(HttpStatusCode.OK, response);

        await using var db = Fixture.CreateDbContext();

        Assert.Equal(World.ForeignWorkspaceId, (await db.Workspaces.SingleAsync(Ct)).Id);
        Assert.Equal(World.ForeignWorkspaceId, (await db.WorkspaceUsers.SingleAsync(Ct)).WorkspaceId);
        Assert.Equal(World.ForeignProjectId, (await db.Projects.SingleAsync(Ct)).Id);
        Assert.Equal(World.ForeignProjectId, (await db.ProjectUsers.SingleAsync(Ct)).ProjectId);
        Assert.Equal(World.ForeignProjectId, (await db.ProjectActivities.SingleAsync(Ct)).ProjectId);
        Assert.Equal(World.ForeignTodoId, (await db.Todos.SingleAsync(Ct)).Id);
    }

    [Fact]
    public async Task Removing_a_user_also_removes_their_project_memberships()
    {
        var response = await RemoveAsync(Actor.Admin, Actor.Member);
        await AssertStatusAsync(HttpStatusCode.OK, response);

        var member = World.UserId(Actor.Member);

        Assert.DoesNotContain(member, await GetWorkspaceRolesAsync(World.WorkspaceId));
        Assert.DoesNotContain(member, await GetProjectRolesAsync(World.ProjectId));
        Assert.DoesNotContain(member, await GetProjectRolesAsync(World.ArchivedProjectId));
        await AssertStatusAsync(HttpStatusCode.NotFound, await SendAsync(Actor.Member, HttpMethod.Get, ProjectUrl));
        await AssertStatusAsync(HttpStatusCode.NotFound, await SendAsync(Actor.Member, HttpMethod.Get, ProjectTodosUrl));
    }

    [Fact]
    public async Task Removing_a_user_keeps_their_memberships_in_other_workspaces()
    {
        await using (var db = Fixture.CreateDbContext())
        {
            db.WorkspaceUsers.Add(new() { WorkspaceId = World.ForeignWorkspaceId, UserId = World.UserId(Actor.Member), RoleName = Role.Viewer });
            db.ProjectUsers.Add(new() { ProjectId = World.ForeignProjectId, UserId = World.UserId(Actor.Member), RoleName = Role.Viewer });
            await db.SaveChangesAsync(Ct);
        }

        await AssertStatusAsync(HttpStatusCode.OK, await RemoveAsync(Actor.Owner, Actor.Member));

        Assert.Contains(World.UserId(Actor.Member), await GetWorkspaceRolesAsync(World.ForeignWorkspaceId));
        Assert.Contains(World.UserId(Actor.Member), await GetProjectRolesAsync(World.ForeignProjectId));
    }

    [Fact]
    public async Task Added_user_gets_the_requested_role()
    {
        await AssertStatusAsync(HttpStatusCode.OK, await AddAsync(Actor.Admin, Actor.Outsider, "Viewer"));

        Assert.Equal("Viewer", (await GetWorkspaceRolesAsync(World.WorkspaceId))[World.UserId(Actor.Outsider)]);
    }

    [Fact]
    public async Task Adding_an_existing_member_is_a_conflict()
    {
        await AssertStatusAsync(HttpStatusCode.Conflict, await AddAsync(Actor.Owner, Actor.Viewer, "Admin"));

        Assert.Equal("Viewer", (await GetWorkspaceRolesAsync(World.WorkspaceId))[World.UserId(Actor.Viewer)]);
    }

    [Fact]
    public async Task Adding_an_unknown_user_is_not_found()
    {
        var response = await SendAsync(Actor.Owner, HttpMethod.Post, $"{WorkspaceUrl}/users", new { userId = "nobody", roleName = "Viewer" });

        await AssertStatusAsync(HttpStatusCode.NotFound, response);
    }

    [Fact]
    public async Task Changing_or_removing_a_non_member_is_not_found()
    {
        await AssertStatusAsync(HttpStatusCode.NotFound, await ChangeRoleAsync(Actor.Owner, Actor.Outsider, "Viewer"));
        await AssertStatusAsync(HttpStatusCode.NotFound, await RemoveAsync(Actor.Owner, Actor.Outsider));
    }

    [Fact]
    public async Task Admin_cannot_act_on_owners_or_create_them()
    {
        var before = await GetDatabaseStateAsync();

        await AssertStatusAsync(HttpStatusCode.Forbidden, await ChangeRoleAsync(Actor.Admin, Actor.Owner, "Viewer"));
        await AssertStatusAsync(HttpStatusCode.Forbidden, await ChangeRoleAsync(Actor.Admin, Actor.Viewer, "Owner"));
        await AssertStatusAsync(HttpStatusCode.Forbidden, await ChangeRoleAsync(Actor.Admin, Actor.Admin, "Owner"));
        await AssertStatusAsync(HttpStatusCode.Forbidden, await AddAsync(Actor.Admin, Actor.Outsider, "Owner"));
        await AssertStatusAsync(HttpStatusCode.Forbidden, await RemoveAsync(Actor.Admin, Actor.Owner));

        Assert.Equal(before, await GetDatabaseStateAsync());
    }

    [Fact]
    public async Task Owner_can_promote_another_owner()
    {
        await AssertStatusAsync(HttpStatusCode.OK, await ChangeRoleAsync(Actor.Owner, Actor.Viewer, "Owner"));

        Assert.Equal("Owner", (await GetWorkspaceRolesAsync(World.WorkspaceId))[World.UserId(Actor.Viewer)]);
    }

    [Fact]
    public async Task Last_owner_cannot_be_demoted_or_removed()
    {
        await AssertStatusAsync(HttpStatusCode.OK, await RemoveAsync(Actor.Owner, Actor.Colleague));
        var before = await GetDatabaseStateAsync();

        await AssertStatusAsync(HttpStatusCode.Conflict, await ChangeRoleAsync(Actor.Owner, Actor.Owner, "Admin"));
        await AssertStatusAsync(HttpStatusCode.Conflict, await RemoveAsync(Actor.Owner, Actor.Owner));
        await AssertStatusAsync(HttpStatusCode.OK, await ChangeRoleAsync(Actor.Owner, Actor.Owner, "Owner"));

        Assert.Equal(before, await GetDatabaseStateAsync());
    }

    [Fact]
    public async Task Sole_owner_of_a_project_cannot_be_removed()
    {
        var before = await GetDatabaseStateAsync();

        var response = await RemoveAsync(Actor.Colleague, Actor.Owner);

        await AssertStatusAsync(HttpStatusCode.Conflict, response);
        await AssertProblemAsync(response, "workspace-sole-project-owner");
        Assert.Equal(before, await GetDatabaseStateAsync());

        await GiveProjectsAnotherOwnerAsync();

        await AssertStatusAsync(HttpStatusCode.OK, await RemoveAsync(Actor.Colleague, Actor.Owner));
    }

    // Both requests would succeed if either ran alone.
    [Fact]
    public async Task Project_keeps_an_owner_while_one_leaves_the_workspace_and_the_other_steps_down()
    {
        for (var i = 0; i < 10; i++)
        {
            await ExecuteSqlAsync($"""
                UPDATE projectmgmt.ProjectUsers SET RoleName = 'Owner' WHERE UserId IN ('{World.UserId(Actor.Admin)}', '{World.UserId(Actor.Viewer)}');
                UPDATE projectmgmt.ProjectUsers SET RoleName = 'Member' WHERE UserId = '{World.UserId(Actor.Owner)}';
                """);

            var responses = await Task.WhenAll(
                RemoveAsync(Actor.Colleague, Actor.Viewer),
                SendAsync(Actor.Admin, HttpMethod.Put, $"{ProjectUrl}/users/{World.UserId(Actor.Admin)}", new { roleName = "Viewer" }));

            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], responses.Select(r => r.StatusCode).Order());
            Assert.Contains("Owner", (await GetProjectRolesAsync(World.ProjectId)).Values);

            await ResetAsync();
        }
    }

    [Fact]
    public async Task User_added_by_a_competing_request_is_a_conflict()
    {
        Fixture.Factory.Interference.BeforeNextSave($"""
            INSERT projectmgmt.WorkspaceUsers (WorkspaceId, UserId, RoleName, JoinedUtc)
            VALUES ('{World.WorkspaceId}', '{World.UserId(Actor.Outsider)}', 'Admin', SYSUTCDATETIME())
            """);

        var response = await AddAsync(Actor.Owner, Actor.Outsider, "Viewer");

        await AssertStatusAsync(HttpStatusCode.Conflict, response);
        await AssertProblemAsync(response, "already-exists");
        Assert.Equal("Admin", (await GetWorkspaceRolesAsync(World.WorkspaceId))[World.UserId(Actor.Outsider)]);
    }

    [Fact]
    public async Task Owner_can_leave_while_there_is_another()
    {
        await GiveProjectsAnotherOwnerAsync();

        await AssertStatusAsync(HttpStatusCode.OK, await RemoveAsync(Actor.Owner, Actor.Owner));

        await AssertStatusAsync(HttpStatusCode.Conflict, await RemoveAsync(Actor.Colleague, Actor.Colleague));
    }

    [Fact]
    public async Task Owners_leaving_at_the_same_time_leave_one_behind()
    {
        for (var i = 0; i < 10; i++)
        {
            await ExecuteSqlAsync($"UPDATE projectmgmt.WorkspaceUsers SET RoleName = 'Owner' WHERE UserId IN ('{World.UserId(Actor.Owner)}', '{World.UserId(Actor.Colleague)}')");

            var responses = await Task.WhenAll(
                ChangeRoleAsync(Actor.Owner, Actor.Owner, "Viewer"),
                ChangeRoleAsync(Actor.Colleague, Actor.Colleague, "Viewer"));

            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], responses.Select(r => r.StatusCode).Order());
            Assert.Contains("Owner", (await GetWorkspaceRolesAsync(World.WorkspaceId)).Values);
        }
    }

    private Task GiveProjectsAnotherOwnerAsync() =>
        ExecuteSqlAsync($"UPDATE projectmgmt.ProjectUsers SET RoleName = 'Owner' WHERE UserId = '{World.UserId(Actor.Admin)}'");

    private Task<HttpResponseMessage> AddAsync(Actor actor, Actor target, string role) =>
        SendAsync(actor, HttpMethod.Post, $"{WorkspaceUrl}/users", new { userId = World.UserId(target), roleName = role });

    private Task<HttpResponseMessage> ChangeRoleAsync(Actor actor, Actor target, string role) =>
        SendAsync(actor, HttpMethod.Put, $"{WorkspaceUrl}/users/{World.UserId(target)}", new { roleName = role });

    private Task<HttpResponseMessage> RemoveAsync(Actor actor, Actor target) =>
        SendAsync(actor, HttpMethod.Delete, $"{WorkspaceUrl}/users/{World.UserId(target)}");
}
