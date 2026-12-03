using Skycamp.ApiService.IntegrationTests.Infrastructure;
using System.Net;
using System.Text.Json.Nodes;

namespace Skycamp.ApiService.IntegrationTests;

public sealed class ValidationTests(ApiFixture fixture) : ApiTest(fixture)
{
    private static readonly string _text101 = new('x', 101);
    private static readonly string _text257 = new('x', 257);
    private static readonly string _text501 = new('x', 501);
    private static readonly string _text4001 = new('x', 4001);
    private static readonly string _mentions21 = string.Concat(Enumerable.Range(0, 21).Select(i => $"@{{{i}}}"));
    private static readonly string _text2001 = new('x', 2001);

    // Endpoint, request body, and the field the error must name.
    public static TheoryData<string, string, string> InvalidBodies() => new()
    {
        { "SyncUserV1", """{ "loginProvider": "", "providerKey": "key" }""", "loginProvider" },
        { "SyncUserV1", """{ "loginProvider": "Auth0", "providerKey": "" }""", "providerKey" },
        { "SyncUserV1", """{ "loginProvider": "Auth0", "providerKey": "key", "email": "nope" }""", "email" },
        { "SyncUserV1", $$"""{ "loginProvider": "Auth0", "providerKey": "key", "displayName": "{{_text101}}" }""", "displayName" },
        { "SyncUserV1", $$"""{ "loginProvider": "Auth0", "providerKey": "key", "avatarUrl": "{{_text257}}" }""", "avatarUrl" },
        { "CreateWorkspaceV1", """{ "name": " " }""", "name" },
        { "CreateWorkspaceV1", $$"""{ "name": "{{_text101}}" }""", "name" },
        { "CreateWorkspaceV1", $$"""{ "name": "ok", "description": "{{_text501}}" }""", "description" },
        { "UpdateWorkspaceV1", """{ "name": "" }""", "name" },
        { "UpdateWorkspaceV1", $$"""{ "name": "{{_text101}}" }""", "name" },
        { "UpdateWorkspaceV1", $$"""{ "name": "ok", "description": "{{_text501}}" }""", "description" },
        { "AddWorkspaceUserV1", """{ "userId": "", "roleName": "Member" }""", "userId" },
        { "AddWorkspaceUserV1", """{ "userId": "user-Outsider", "roleName": "Emperor" }""", "roleName" },
        { "UpdateWorkspaceUserV1", """{ "roleName": "" }""", "roleName" },
        { "UpdateWorkspaceUserV1", """{ "roleName": "owner" }""", "roleName" },
        { "CreateProjectV1", """{ "name": "" }""", "name" },
        { "CreateProjectV1", $$"""{ "name": "{{_text101}}" }""", "name" },
        { "CreateProjectV1", $$"""{ "name": "ok", "description": "{{_text501}}" }""", "description" },
        { "UpdateProjectV1", """{ "name": "" }""", "name" },
        { "UpdateProjectV1", $$"""{ "name": "{{_text101}}" }""", "name" },
        { "UpdateProjectV1", $$"""{ "name": "ok", "description": "{{_text501}}" }""", "description" },
        { "UpdateProjectDatesV1", """{ "endDate": "2030-01-01" }""", "startDate" },
        { "UpdateProjectDatesV1", """{ "startDate": "2030-01-01" }""", "endDate" },
        { "UpdateProjectDatesV1", """{ "startDate": "2030-01-02", "endDate": "2030-01-01" }""", "endDate" },
        { "UpdateProjectProgressV1", """{ "progress": -0.01 }""", "progress" },
        { "UpdateProjectProgressV1", """{ "progress": 1.01 }""", "progress" },
        { "AddProjectUserV1", """{ "userId": "", "roleName": "Member" }""", "userId" },
        { "AddProjectUserV1", """{ "userId": "user-Colleague", "roleName": "Emperor" }""", "roleName" },
        { "UpdateProjectUserV1", """{ "roleName": "Emperor" }""", "roleName" },
        { "CreateTodoV1", """{ "text": " " }""", "text" },
        { "CreateTodoV1", $$"""{ "text": "{{_text501}}" }""", "text" },
        { "CreateTodoV1", $$"""{ "text": "ok", "notes": "{{_text2001}}" }""", "notes" },
        { "UpdateTodoV1", """{ "text": "" }""", "text" },
        { "UpdateTodoV1", $$"""{ "text": "{{_text501}}" }""", "text" },
        { "UpdateTodoV1", $$"""{ "text": "ok", "notes": "{{_text2001}}" }""", "notes" },
        { "MoveTodoV1", """{ }""", "columnId" },
        { "CreateBoardColumnV1", """{ "name": " " }""", "name" },
        { "CreateBoardColumnV1", $$"""{ "name": "{{_text101}}" }""", "name" },
        { "CreateBoardColumnV1", """{ "name": "ok", "wipLimit": 0 }""", "wipLimit" },
        { "UpdateBoardColumnV1", """{ "name": "" }""", "name" },
        { "UpdateBoardColumnV1", """{ "name": "ok", "wipLimit": 1001 }""", "wipLimit" },
        { "ReorderBoardColumnsV1", """{ "columnIds": [] }""", "columnIds" },
        { "CreateCommentV1", """{ "body": " " }""", "body" },
        { "CreateCommentV1", $$"""{ "body": "{{_text4001}}" }""", "body" },
        { "CreateCommentV1", """{ "body": "a\u0000b" }""", "body" },
        { "CreateCommentV1", $$"""{ "body": "{{_mentions21}}" }""", "body" },
        { "UpdateCommentV1", """{ }""", "body" },
        { "UpdateCommentV1", $$"""{ "body": "{{_text4001}}" }""", "body" },
        { "UpdateNotificationPreferencesV1", """{ "disabledTypes": null }""", "disabledTypes" },
        { "UpdateNotificationPreferencesV1", """{ "timeZoneId": "Moon/Base" }""", "timeZoneId" }
    };

    public static TheoryData<string> EndpointsWithRouteIds() =>
        [.. EndpointCatalog.All.Values.Where(e => e.IsScoped).Select(e => e.Name)];

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task Invalid_body_is_rejected(string endpointName, string body, string field)
    {
        var endpoint = EndpointCatalog.All[endpointName];
        var before = await GetDatabaseStateAsync();

        var response = await SendAsync(endpoint.Allowed[0], endpoint.Method, endpoint.Path(World.Own), JsonNode.Parse(body));

        await AssertStatusAsync(HttpStatusCode.BadRequest, response);
        var problem = await AssertProblemAsync(response, "validation-failed");
        Assert.NotEqual(0, problem.GetProperty("errors").GetProperty(field).GetArrayLength());
        Assert.Equal(before, await GetDatabaseStateAsync());
    }

    [Theory]
    [MemberData(nameof(EndpointsWithRouteIds))]
    public async Task Empty_route_ids_are_rejected(string endpointName)
    {
        var endpoint = EndpointCatalog.All[endpointName];
        var ids = new World.Ids(default, default, default, default, default, default, default, default, default);

        var response = await SendAsync(Actor.Owner, endpoint.Method, endpoint.Path(ids), endpoint.Body?.Invoke(ids));

        await AssertStatusAsync(HttpStatusCode.BadRequest, response);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public async Task Activity_limit_must_be_in_range(int limit)
    {
        var response = await SendAsync(Actor.Owner, HttpMethod.Get, $"/projectmanagement/projects/{World.ProjectId}/activities?limit={limit}");

        await AssertStatusAsync(HttpStatusCode.BadRequest, response);
    }
}
