using Skycamp.ApiService.IntegrationTests.Infrastructure;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Skycamp.ApiService.IntegrationTests;

public sealed class UserTests(ApiFixture fixture) : ApiTest(fixture)
{
    [Fact]
    public async Task Sync_creates_then_updates_the_same_user()
    {
        var created = await SyncAsync("Newcomer");
        var updated = await SyncAsync("Regular");

        Assert.True(created.GetProperty("created").GetBoolean());
        Assert.False(updated.GetProperty("created").GetBoolean());
        Assert.Equal(created.GetProperty("userId").GetString(), updated.GetProperty("userId").GetString());

        var user = await GetJsonAsync(Actor.Operator, $"/users/{created.GetProperty("userId").GetString()}");

        Assert.Equal("Regular", user.GetProperty("displayName").GetString());
        Assert.Equal("newcomer@example.test", user.GetProperty("email").GetString());
    }

    [Fact]
    public async Task Unknown_user_is_not_found()
    {
        await AssertStatusAsync(HttpStatusCode.NotFound, await SendAsync(Actor.Operator, HttpMethod.Get, "/users/nobody"));
    }

    [Fact]
    public async Task Subjects_that_differ_in_case_are_different_users()
    {
        var lower = await SyncAsync("Lower");
        var upper = await SyncAsync("Upper", "auth0|NEWCOMER");

        Assert.True(upper.GetProperty("created").GetBoolean());
        Assert.NotEqual(lower.GetProperty("userId").GetString(), upper.GetProperty("userId").GetString());
        Assert.Equal("Lower", (await GetJsonAsync(Actor.Operator, $"/users/{lower.GetProperty("userId").GetString()}")).GetProperty("displayName").GetString());
    }

    [Fact]
    public async Task Caller_is_not_taken_for_a_user_whose_subject_differs_in_case()
    {
        await ExecuteSqlAsync("UPDATE AspNetUsers SET UserName = UPPER(UserName), NormalizedUserName = UPPER(NormalizedUserName) WHERE Id = 'user-Owner'");

        var response = await SendAsync(Actor.Owner, HttpMethod.Get, "/projectmanagement/workspaces");

        await AssertStatusAsync(HttpStatusCode.Forbidden, response);
        await AssertProblemAsync(response, "user-not-synced");
    }

    private async Task<JsonElement> SyncAsync(string displayName, string subject = "auth0|newcomer")
    {
        var response = await SendAsync(Actor.Operator, HttpMethod.Post, "/users/sync", new
        {
            loginProvider = "Auth0",
            providerKey = subject,
            email = "newcomer@example.test",
            emailVerified = true,
            displayName
        });
        await AssertStatusAsync(HttpStatusCode.OK, response);

        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }
}
