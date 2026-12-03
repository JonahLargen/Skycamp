using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Skycamp.ApiService.Data.ProjectManagement;
using Skycamp.ApiService.IntegrationTests.Infrastructure;
using System.Net;

namespace Skycamp.ApiService.IntegrationTests;

public sealed class EndpointAccessTests(ApiFixture fixture) : ApiTest(fixture)
{
    public static TheoryData<string, Actor, HttpStatusCode> Matrix()
    {
        var data = new TheoryData<string, Actor, HttpStatusCode>();

        foreach (var endpoint in EndpointCatalog.All.Values)
        {
            foreach (var actor in Enum.GetValues<Actor>())
            {
                data.Add(endpoint.Name, actor, endpoint.ExpectedFor(actor));
            }
        }

        return data;
    }

    public static TheoryData<string> WorkspaceEndpoints() => Names(e => e.HasWorkspace);

    public static TheoryData<string> ProjectEndpoints() => Names(e => e.HasProject);

    public static TheoryData<string> NestedProjectEndpoints() => Names(e => e.IsNestedInWorkspace);

    public static TheoryData<string> FlatProjectEndpoints() => Names(e => e.HasProject && !e.IsNestedInWorkspace);

    public static TheoryData<string> TodoEndpoints() => Names(e => e.HasTodo);

    public static TheoryData<string> CommentEndpoints() => Names(e => e.HasComment);

    public static TheoryData<string> EndpointsRejectingArchivedProjects() => Names(e => e.RejectsArchived);

    [Fact]
    public void Catalog_covers_every_endpoint()
    {
        var mapped = Fixture.Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Where(e => e.Metadata.GetMetadata<FastEndpoints.EndpointDefinition>() is not null)
            .Select(e => e.Metadata.GetRequiredMetadata<IEndpointNameMetadata>().EndpointName);

        Assert.Equal(mapped.Order(), EndpointCatalog.All.Keys.Order());
    }

    [Theory]
    [MemberData(nameof(Matrix))]
    public async Task Access_follows_role(string endpoint, Actor actor, HttpStatusCode expected)
    {
        var before = await GetDatabaseStateAsync();

        var response = await SendAsync(actor, EndpointCatalog.All[endpoint], World.Own);

        await AssertStatusAsync(expected, response);

        if (expected != HttpStatusCode.OK)
        {
            Assert.Equal(before, await GetDatabaseStateAsync());
            await AssertProblemAsync(response);
        }
    }

    // A workspace cannot be deleted over the heads of those in projects that the caller does not even see. The matrix
    // covers the other case, in which Colleague deletes a workspace with projects that they see without belonging to them.
    [Theory]
    [InlineData(Actor.Colleague, HttpStatusCode.Conflict)]
    [InlineData(Actor.Owner, HttpStatusCode.OK)]
    [InlineData(Actor.Admin, HttpStatusCode.OK)]
    [InlineData(Actor.Member, HttpStatusCode.Forbidden)]
    public async Task Workspace_with_restricted_projects_is_deleted_only_by_those_who_see_them(Actor actor, HttpStatusCode expected)
    {
        await ExecuteSqlAsync($"UPDATE projectmgmt.Projects SET IsAllAccess = 0 WHERE Id = '{World.ProjectId}'");
        var before = await GetDatabaseStateAsync();

        var response = await SendAsync(actor, EndpointCatalog.All["DeleteWorkspaceV1"], World.Own);

        await AssertStatusAsync(expected, response);

        if (expected != HttpStatusCode.OK)
        {
            await AssertProblemAsync(response, expected == HttpStatusCode.Conflict ? "workspace-hidden-projects" : "workspace-forbidden");
            Assert.Equal(before, await GetDatabaseStateAsync());
        }
    }

    // Only Colleague could otherwise tell a restricted project of their workspace from one that does not exist.
    [Theory]
    [MemberData(nameof(ProjectEndpoints))]
    public async Task Restricted_project_is_not_found_by_workspace_members_outside_it(string endpoint)
    {
        await ExecuteSqlAsync("UPDATE projectmgmt.Projects SET IsAllAccess = 0");

        var response = await SendAsync(Actor.Colleague, EndpointCatalog.All[endpoint], World.Own);

        await AssertStatusAsync(HttpStatusCode.NotFound, response);
    }

    [Theory]
    [MemberData(nameof(WorkspaceEndpoints))]
    public async Task Unknown_workspace_is_not_found(string endpoint)
    {
        var response = await SendAsync(Actor.Owner, EndpointCatalog.All[endpoint], World.Own with { WorkspaceId = Guid.NewGuid() });

        await AssertStatusAsync(HttpStatusCode.NotFound, response);
    }

    [Theory]
    [MemberData(nameof(ProjectEndpoints))]
    public async Task Unknown_project_is_not_found(string endpoint)
    {
        var ids = World.Own with { ProjectId = Guid.NewGuid(), ArchivedProjectId = Guid.NewGuid() };

        var response = await SendAsync(Actor.Owner, EndpointCatalog.All[endpoint], ids);

        await AssertStatusAsync(HttpStatusCode.NotFound, response);
    }

    [Theory]
    [MemberData(nameof(TodoEndpoints))]
    public async Task Unknown_todo_is_not_found(string endpoint)
    {
        var response = await SendAsync(Actor.Owner, EndpointCatalog.All[endpoint], World.Own with { TodoId = Guid.NewGuid() });

        await AssertStatusAsync(HttpStatusCode.NotFound, response);
    }

    // The caller is entitled to the project but names a workspace that does not contain it.
    [Theory]
    [MemberData(nameof(NestedProjectEndpoints))]
    public async Task Project_is_not_found_under_another_workspace(string endpoint)
    {
        await GrantOwnerForeignWorkspaceAsync();
        var before = await GetDatabaseStateAsync();

        var response = await SendAsync(Actor.Owner, EndpointCatalog.All[endpoint], World.Own with { WorkspaceId = World.ForeignWorkspaceId });

        await AssertStatusAsync(HttpStatusCode.NotFound, response);
        Assert.Equal(before, await GetDatabaseStateAsync());
    }

    // The caller is entitled to the workspace but names a project that belongs to another one.
    [Theory]
    [MemberData(nameof(NestedProjectEndpoints))]
    public async Task Foreign_project_is_not_found_under_own_workspace(string endpoint)
    {
        var ids = World.Own with { ProjectId = World.ForeignProjectId, ArchivedProjectId = World.ForeignProjectId };
        var before = await GetDatabaseStateAsync();

        var response = await SendAsync(Actor.Owner, EndpointCatalog.All[endpoint], ids);

        await AssertStatusAsync(HttpStatusCode.NotFound, response);
        Assert.Equal(before, await GetDatabaseStateAsync());
    }

    [Theory]
    [MemberData(nameof(FlatProjectEndpoints))]
    public async Task Foreign_project_is_not_found(string endpoint)
    {
        var response = await SendAsync(Actor.Owner, EndpointCatalog.All[endpoint], World.Own with { ProjectId = World.ForeignProjectId });

        await AssertStatusAsync(HttpStatusCode.NotFound, response);
    }

    [Theory]
    [MemberData(nameof(TodoEndpoints))]
    public async Task Foreign_todo_is_not_found(string endpoint)
    {
        var before = await GetDatabaseStateAsync();

        var response = await SendAsync(Actor.Owner, EndpointCatalog.All[endpoint], World.Own with { TodoId = World.ForeignTodoId });

        await AssertStatusAsync(HttpStatusCode.NotFound, response);
        Assert.Equal(before, await GetDatabaseStateAsync());
    }

    [Theory]
    [MemberData(nameof(CommentEndpoints))]
    public async Task Unknown_and_foreign_comments_are_not_found(string endpoint)
    {
        var before = await GetDatabaseStateAsync();

        foreach (var id in new[] { Guid.NewGuid(), World.ForeignCommentId })
        {
            var response = await SendAsync(Actor.Owner, EndpointCatalog.All[endpoint], World.Own with { CommentId = id });

            await AssertStatusAsync(HttpStatusCode.NotFound, response);
            await AssertProblemAsync(response, "comment-not-found");
        }

        Assert.Equal(before, await GetDatabaseStateAsync());
    }

    [Theory]
    [MemberData(nameof(EndpointsRejectingArchivedProjects))]
    public async Task Archived_project_cannot_be_changed(string endpoint)
    {
        var ids = World.Own with { ProjectId = World.ArchivedProjectId, TodoId = World.ArchivedTodoId, CommentId = World.ArchivedCommentId };

        var before = await GetDatabaseStateAsync();

        var response = await SendAsync(Actor.Owner, EndpointCatalog.All[endpoint], ids);

        await AssertStatusAsync(HttpStatusCode.BadRequest, response);
        await AssertProblemAsync(response, "project-archived");
        Assert.Equal(before, await GetDatabaseStateAsync());
    }

    [Theory]
    [MemberData(nameof(EndpointsRejectingArchivedProjects))]
    public async Task Archived_state_is_not_revealed_to_outsiders(string endpoint)
    {
        var ids = World.Own with { ProjectId = World.ArchivedProjectId, TodoId = World.ArchivedTodoId, CommentId = World.ArchivedCommentId };

        var response = await SendAsync(Actor.Outsider, EndpointCatalog.All[endpoint], ids);

        await AssertStatusAsync(HttpStatusCode.NotFound, response);
    }

    [Fact]
    public async Task Active_state_is_not_revealed_to_outsiders()
    {
        var ids = World.Own with { ArchivedProjectId = World.ProjectId };

        var response = await SendAsync(Actor.Outsider, EndpointCatalog.All["UnarchiveProjectV1"], ids);

        await AssertStatusAsync(HttpStatusCode.NotFound, response);
    }

    private Task<HttpResponseMessage> SendAsync(Actor actor, EndpointCase endpoint, World.Ids ids) =>
        SendAsync(actor, endpoint.Method, endpoint.Path(ids), endpoint.Body?.Invoke(ids));

    private async Task GrantOwnerForeignWorkspaceAsync()
    {
        await using var db = Fixture.CreateDbContext();

        db.WorkspaceUsers.Add(new()
        {
            WorkspaceId = World.ForeignWorkspaceId,
            UserId = World.UserId(Actor.Owner),
            RoleName = Role.Owner
        });

        await db.SaveChangesAsync(Ct);
    }

    private static TheoryData<string> Names(Func<EndpointCase, bool> predicate) =>
        [.. EndpointCatalog.All.Values.Where(predicate).Select(e => e.Name)];
}
