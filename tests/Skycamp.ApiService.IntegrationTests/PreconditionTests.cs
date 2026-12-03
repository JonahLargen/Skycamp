using Skycamp.ApiService.IntegrationTests.Infrastructure;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Skycamp.ApiService.IntegrationTests;

public sealed class PreconditionTests(ApiFixture fixture) : ApiTest(fixture)
{
    private static readonly string[] _projectWrites =
        ["UpdateProjectV1", "DeleteProjectV1", "UpdateProjectDatesV1", "DeleteProjectDatesV1", "UpdateProjectProgressV1"];

    private static readonly string[] _workspaceWrites = ["UpdateWorkspaceV1", "DeleteWorkspaceV1"];

    private static readonly string[] _todoWrites = ["UpdateTodoV1", "ToggleTodoCompleteV1", "MoveTodoV1", "DeleteTodoV1"];

    private static readonly string[] _columnWrites = ["UpdateBoardColumnV1", "DeleteBoardColumnV1"];

    public static TheoryData<string> VersionedWrites() => [.. _projectWrites, .. _workspaceWrites, .. _todoWrites, .. _columnWrites];

    [Theory]
    [MemberData(nameof(VersionedWrites))]
    public async Task Current_version_is_accepted(string endpointName)
    {
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(endpointName, $"\"{await GetVersionAsync(endpointName)}\""));
    }

    [Theory]
    [MemberData(nameof(VersionedWrites))]
    public async Task Outdated_version_is_rejected(string endpointName)
    {
        var version = await GetVersionAsync(endpointName);
        await TouchAsync();
        var before = await GetDatabaseStateAsync();

        var response = await SendAsync(endpointName, $"\"{version}\"");

        await AssertStatusAsync(HttpStatusCode.PreconditionFailed, response);
        await AssertProblemAsync(response, "version-mismatch");
        Assert.Equal(before, await GetDatabaseStateAsync());
    }

    [Theory]
    [MemberData(nameof(VersionedWrites))]
    public async Task Version_is_required(string endpointName)
    {
        var before = await GetDatabaseStateAsync();

        var response = await SendAsync(endpointName, ifMatch: null);

        await AssertStatusAsync(HttpStatusCode.PreconditionRequired, response);
        await AssertProblemAsync(response, "version-required");
        Assert.Equal(before, await GetDatabaseStateAsync());
    }

    // The version still matches when the handler checks it.
    [Theory]
    [MemberData(nameof(VersionedWrites))]
    public async Task Change_between_check_and_save_is_rejected(string endpointName)
    {
        var version = await GetVersionAsync(endpointName);
        Fixture.Factory.Interference.BeforeNextSave(TouchAsync);

        var response = await SendAsync(endpointName, $"\"{version}\"");

        await AssertStatusAsync(HttpStatusCode.PreconditionFailed, response);
        await AssertProblemAsync(response, "version-mismatch");
    }

    [Theory]
    [InlineData("\"0000000000000000\"", HttpStatusCode.PreconditionFailed, "version-mismatch")]
    [InlineData("\"nonsense\"", HttpStatusCode.PreconditionFailed, "version-mismatch")]
    [InlineData("nonsense", HttpStatusCode.BadRequest, "version-malformed")]
    public async Task Unknown_tag_is_rejected(string ifMatch, HttpStatusCode status, string code)
    {
        var response = await SendAsync("UpdateProjectV1", ifMatch);

        await AssertStatusAsync(status, response);
        await AssertProblemAsync(response, code);
    }

    [Fact]
    public async Task Weak_tag_does_not_match()
    {
        var response = await SendAsync("UpdateProjectV1", $"W/\"{await GetVersionAsync("UpdateProjectV1")}\"");

        await AssertStatusAsync(HttpStatusCode.PreconditionFailed, response);
    }

    [Fact]
    public async Task One_of_several_tags_is_enough()
    {
        var response = await SendAsync("UpdateProjectV1", $"\"0000000000000000\", \"{await GetVersionAsync("UpdateProjectV1")}\"");

        await AssertStatusAsync(HttpStatusCode.OK, response);
    }

    [Fact]
    public async Task Missing_access_is_reported_before_a_version_mismatch()
    {
        var response = await SendAsync(Actor.Outsider, HttpMethod.Delete, ProjectUrl, null, ("If-Match", "\"0000000000000000\""));

        await AssertStatusAsync(HttpStatusCode.NotFound, response);
    }

    [Fact]
    public async Task ETag_of_a_project_can_be_sent_back()
    {
        var tag = (await SendAsync(Actor.Owner, HttpMethod.Get, ProjectUrl)).Headers.ETag!;

        Assert.False(tag.IsWeak);
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync("UpdateProjectV1", tag.Tag));
        await AssertStatusAsync(HttpStatusCode.PreconditionFailed, await SendAsync("UpdateProjectV1", tag.Tag));
    }

    // Only the project's own fields take part in the precondition.
    [Fact]
    public async Task Member_change_does_not_block_an_edit()
    {
        var tag = (await SendAsync(Actor.Owner, HttpMethod.Get, ProjectUrl)).Headers.ETag!;
        await RemoveViewerAsync();

        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync("UpdateProjectV1", tag.Tag));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Unchanged_project_is_not_sent_again(bool isWeak)
    {
        var tag = (await SendAsync(Actor.Owner, HttpMethod.Get, ProjectUrl)).Headers.ETag!;

        var response = await GetAsync(Actor.Owner, isWeak ? $"W/{tag.Tag}" : tag.Tag);

        await AssertStatusAsync(HttpStatusCode.NotModified, response);
        Assert.Equal(tag, response.Headers.ETag);
        Assert.True(response.Headers.CacheControl!.Private);
        Assert.True(response.Headers.CacheControl.NoCache);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(Ct));
    }

    [Fact]
    public async Task Changed_members_are_sent_again()
    {
        var tag = (await SendAsync(Actor.Owner, HttpMethod.Get, ProjectUrl)).Headers.ETag!;
        await RemoveViewerAsync();

        await AssertStatusAsync(HttpStatusCode.OK, await GetAsync(Actor.Owner, tag.Tag));
    }

    [Fact]
    public async Task Tag_of_another_caller_does_not_match_or_grant_access()
    {
        var tag = (await SendAsync(Actor.Owner, HttpMethod.Get, ProjectUrl)).Headers.ETag!;

        await AssertStatusAsync(HttpStatusCode.OK, await GetAsync(Actor.Viewer, tag.Tag));
        await AssertStatusAsync(HttpStatusCode.NotFound, await GetAsync(Actor.Outsider, tag.Tag));
        await AssertStatusAsync(HttpStatusCode.NotFound, await GetAsync(Actor.Outsider, "*"));
    }

    [Fact]
    public async Task Unchanged_user_is_not_sent_again()
    {
        var path = $"/users/{World.UserId(Actor.Owner)}";
        var tag = (await SendAsync(Actor.Operator, HttpMethod.Get, path)).Headers.ETag!;

        await AssertStatusAsync(HttpStatusCode.NotModified, await SendAsync(Actor.Operator, HttpMethod.Get, path, null, ("If-None-Match", tag.Tag)));
    }

    private Task<HttpResponseMessage> GetAsync(Actor actor, string tag) =>
        SendAsync(actor, HttpMethod.Get, ProjectUrl, null, ("If-None-Match", tag));

    private Task<HttpResponseMessage> SendAsync(string endpointName, string? ifMatch)
    {
        var endpoint = EndpointCatalog.All[endpointName];

        return SendAsync(Actor.Owner, endpoint.Method, endpoint.Path(World.Own), endpoint.Body?.Invoke(World.Own), ("If-Match", ifMatch));
    }

    private async Task RemoveViewerAsync() => await AssertStatusAsync(
        HttpStatusCode.OK,
        await SendAsync(Actor.Owner, HttpMethod.Delete, $"{ProjectUrl}/users/{World.UserId(Actor.Viewer)}"));

    // Names the column because the writes keep the done column locked.
    private Task TouchAsync() => ExecuteSqlAsync($"""
        UPDATE projectmgmt.Workspaces SET Description = 'Written by someone else';
        UPDATE projectmgmt.Projects SET Description = 'Written by someone else';
        UPDATE projectmgmt.Todos SET Notes = 'Written by someone else';
        UPDATE projectmgmt.BoardColumns SET Name = 'Written by someone else' WHERE Id = '{World.ColumnId}';
        """);

    private async Task<string> GetVersionAsync(string endpointName)
    {
        if (_projectWrites.Contains(endpointName))
        {
            return (await GetJsonAsync(Actor.Owner, ProjectUrl)).GetProperty("version").GetString()!;
        }

        if (_columnWrites.Contains(endpointName))
        {
            var board = await GetJsonAsync(Actor.Owner, $"/todomanagement/projects/{World.ProjectId}/board");

            return board.GetProperty("columns")[0].GetProperty("version").GetString()!;
        }

        var (path, list, id) = _workspaceWrites.Contains(endpointName)
            ? ("/projectmanagement/workspaces", "workspaces", World.WorkspaceId)
            : (ProjectTodosUrl, "todos", World.TodoId);

        var items = (await GetJsonAsync(Actor.Owner, path)).GetProperty(list).Deserialize<List<Item>>(JsonSerializerOptions.Web)!;

        return items.Single(i => i.Id == id).Version;
    }

    private sealed record Item(Guid Id, string Version);
}
