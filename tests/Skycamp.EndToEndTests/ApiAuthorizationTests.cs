using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Skycamp.EndToEndTests;

// One collection, because tests change settings of the shared realm.
[Collection("Skycamp")]
[Trait("Category", "EndToEnd")]
public sealed class ApiAuthorizationTests(SkycampFixture fixture) : IDisposable
{
    private const string BobSubject = "3b1f7e52-6d0c-4c1e-9a53-0f6f4f6b0a02";

    private readonly HttpClient _api = fixture.CreateApiClient();

    public void Dispose() => _api.Dispose();

    [Fact]
    public async Task Anonymous_calls_are_rejected()
    {
        using var response = await _api.GetAsync("/projectmanagement/workspaces/v1", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task User_token_reads_the_seeded_workspaces()
    {
        await AuthorizeAsync(fixture.Keycloak.GetUserTokenAsync("bob", TestContext.Current.CancellationToken));

        var body = await _api.GetFromJsonAsync<JsonObject>("/projectmanagement/workspaces/v1", TestContext.Current.CancellationToken);

        var names = body!["workspaces"]!.AsArray().Select(w => w!["name"]!.GetValue<string>());
        Assert.Equal(["Product Studio"], names);
    }

    [Fact]
    public async Task User_token_cannot_sync_users()
    {
        await AuthorizeAsync(fixture.Keycloak.GetUserTokenAsync("bob", TestContext.Current.CancellationToken));

        using var response = await PostSyncAsync();

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Service_token_syncs_the_seeded_user()
    {
        await AuthorizeAsync(fixture.Keycloak.GetServiceTokenAsync(TestContext.Current.CancellationToken));

        using var response = await PostSyncAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken);
        Assert.False(body!["created"]!.GetValue<bool>());
        Assert.Equal(Guid.Parse(BobSubject).ToString("N"), body["userId"]!.GetValue<string>());
    }

    private async Task AuthorizeAsync(Task<string> token) =>
        _api.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await token);

    private Task<HttpResponseMessage> PostSyncAsync() => _api.PostAsJsonAsync(
        "/users/sync/v1",
        new
        {
            loginProvider = "keycloak",
            providerKey = BobSubject,
            email = "bob@skycamp.example",
            emailVerified = true,
            displayName = "Bob Bennett"
        },
        TestContext.Current.CancellationToken);
}
