using Skycamp.ApiService.IntegrationTests.Infrastructure;
using System.Net;

namespace Skycamp.ApiService.IntegrationTests;

public sealed class ProblemTests(ApiFixture fixture) : ApiTest(fixture)
{
    [Fact]
    public async Task Unsynchronized_caller_is_told_so()
    {
        var response = await SendAsync(Actor.Stranger, HttpMethod.Get, "/projectmanagement/workspaces");

        await AssertStatusAsync(HttpStatusCode.Forbidden, response);
        await AssertProblemAsync(response, "user-not-synced");
    }

    [Fact]
    public async Task Missing_permission_and_missing_resource_have_different_codes()
    {
        await AssertProblemAsync(await SendAsync(Actor.Viewer, HttpMethod.Delete, ProjectUrl), "project-forbidden");
        await AssertProblemAsync(await SendAsync(Actor.Outsider, HttpMethod.Delete, ProjectUrl), "project-not-found");
        await AssertProblemAsync(await SendAsync(Actor.Viewer, HttpMethod.Delete, WorkspaceUrl), "workspace-forbidden");
        await AssertProblemAsync(await SendAsync(Actor.Outsider, HttpMethod.Delete, WorkspaceUrl), "workspace-not-found");
        await AssertProblemAsync(await SendAsync(Actor.Outsider, HttpMethod.Delete, TodoUrl), "todo-not-found");
    }

    [Fact]
    public async Task Unmatched_route_is_a_problem()
    {
        var response = await SendAsync(Actor.Owner, HttpMethod.Get, "/nowhere");

        await AssertStatusAsync(HttpStatusCode.NotFound, response);
        await AssertProblemAsync(response, "not-found");
    }

    [Fact]
    public async Task Unreadable_request_is_a_validation_problem()
    {
        var response = await SendAsync(Actor.Owner, HttpMethod.Get, "/projectmanagement/workspaces/not-a-guid/users");

        await AssertStatusAsync(HttpStatusCode.BadRequest, response);
        await AssertProblemAsync(response, "validation-failed");
    }

    [Fact]
    public async Task Stale_write_is_a_conflict()
    {
        Fixture.Factory.Interference.BeforeNextSave("UPDATE projectmgmt.Projects SET Description = 'Written by someone else'");

        var response = await SendAsync(Actor.Owner, HttpMethod.Put, ProjectUrl, new { name = "Renamed" });

        await AssertStatusAsync(HttpStatusCode.Conflict, response);
        await AssertProblemAsync(response, "concurrency-conflict");
    }

    [Fact]
    public async Task Write_to_something_deleted_in_the_meantime_is_a_conflict()
    {
        Fixture.Factory.Interference.BeforeNextSave($"DELETE FROM projectmgmt.Todos WHERE Id = '{World.TodoId}'");

        var response = await SendAsync(Actor.Owner, HttpMethod.Post, $"{TodoUrl}/comments", new { body = "Too late" });

        await AssertStatusAsync(HttpStatusCode.Conflict, response);
        await AssertProblemAsync(response, "concurrency-conflict");
    }

    [Fact]
    public async Task Unexpected_failure_reveals_nothing()
    {
        Fixture.Factory.Interference.FailNextSave(new InvalidOperationException("Secret detail"));

        var response = await SendAsync(Actor.Owner, HttpMethod.Put, ProjectUrl, new { name = "Renamed" });

        await AssertStatusAsync(HttpStatusCode.InternalServerError, response);
        await AssertProblemAsync(response, "internal-server-error");
        Assert.DoesNotContain("Secret", await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }
}
