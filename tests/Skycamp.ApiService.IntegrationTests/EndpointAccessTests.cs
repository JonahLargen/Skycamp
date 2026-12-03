using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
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

    public static TheoryData<string, HttpStatusCode> WorkspaceEndpoints() =>
        [.. EndpointCatalog.All.Values.Where(e => e.UnknownWorkspace.HasValue).Select(e => (e.Name, e.UnknownWorkspace!.Value))];

    public static TheoryData<string> ProjectEndpoints() => Names(e => e.HasProject);

    public static TheoryData<string> NestedProjectEndpoints() => Names(e => e.IsNestedInWorkspace);

    public static TheoryData<string> FlatProjectEndpoints() => Names(e => e.HasProject && !e.IsNestedInWorkspace);

    public static TheoryData<string> TodoEndpoints() => Names(e => e.HasTodo);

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
        }
    }

    [Theory]
    [MemberData(nameof(WorkspaceEndpoints))]
    public async Task Unknown_workspace_is_rejected(string endpoint, HttpStatusCode expected)
    {
        var response = await SendAsync(Actor.Owner, EndpointCatalog.All[endpoint], World.Own with { WorkspaceId = Guid.NewGuid() });

        await AssertStatusAsync(expected, response);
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
    public async Task Foreign_project_is_forbidden(string endpoint)
    {
        var response = await SendAsync(Actor.Owner, EndpointCatalog.All[endpoint], World.Own with { ProjectId = World.ForeignProjectId });

        await AssertStatusAsync(HttpStatusCode.Forbidden, response);
    }

    [Theory]
    [MemberData(nameof(TodoEndpoints))]
    public async Task Foreign_todo_is_forbidden(string endpoint)
    {
        var before = await GetDatabaseStateAsync();

        var response = await SendAsync(Actor.Owner, EndpointCatalog.All[endpoint], World.Own with { TodoId = World.ForeignTodoId });

        await AssertStatusAsync(HttpStatusCode.Forbidden, response);
        Assert.Equal(before, await GetDatabaseStateAsync());
    }

    [Theory]
    [MemberData(nameof(EndpointsRejectingArchivedProjects))]
    public async Task Archived_project_cannot_be_changed(string endpoint)
    {
        var ids = World.Own with { ProjectId = World.ArchivedProjectId };

        var response = await SendAsync(Actor.Owner, EndpointCatalog.All[endpoint], ids);

        await AssertStatusAsync(HttpStatusCode.BadRequest, response);
    }

    [Theory]
    [MemberData(nameof(EndpointsRejectingArchivedProjects))]
    public async Task Archived_state_is_not_revealed_to_outsiders(string endpoint)
    {
        var ids = World.Own with { ProjectId = World.ArchivedProjectId };

        var response = await SendAsync(Actor.Outsider, EndpointCatalog.All[endpoint], ids);

        await AssertStatusAsync(HttpStatusCode.Forbidden, response);
    }

    [Fact]
    public async Task Active_state_is_not_revealed_to_outsiders()
    {
        var ids = World.Own with { ArchivedProjectId = World.ProjectId };

        var response = await SendAsync(Actor.Outsider, EndpointCatalog.All["UnarchiveProjectV1"], ids);

        await AssertStatusAsync(HttpStatusCode.Forbidden, response);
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
            RoleName = "Owner"
        });

        await db.SaveChangesAsync(Ct);
    }

    private static TheoryData<string> Names(Func<EndpointCase, bool> predicate) =>
        [.. EndpointCatalog.All.Values.Where(predicate).Select(e => e.Name)];
}
