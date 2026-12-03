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

    private async Task<JsonElement> SyncAsync(string displayName)
    {
        var response = await SendAsync(Actor.Operator, HttpMethod.Post, "/users/sync", new
        {
            loginProvider = "Auth0",
            providerKey = "auth0|newcomer",
            email = "newcomer@example.test",
            emailVerified = true,
            displayName
        });
        await AssertStatusAsync(HttpStatusCode.OK, response);

        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }
}
