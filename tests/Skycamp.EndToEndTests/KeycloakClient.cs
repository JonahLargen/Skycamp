using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Skycamp.EndToEndTests;

public sealed class KeycloakClient(HttpClient http, string adminPassword, string webClientSecret, string userSyncClientSecret) : IDisposable
{
    private const string RealmAdminPath = "/admin/realms/skycamp";

    public Task<string> GetServiceTokenAsync(CancellationToken cancellationToken) =>
        GetTokenAsync("skycamp", new()
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = "skycamp-user-sync",
            ["client_secret"] = userSyncClientSecret
        }, cancellationToken);

    // The realm does not allow password grants. This turns them on for the web client so that a test can call the API as a user.
    public async Task<string> GetUserTokenAsync(string userName, CancellationToken cancellationToken)
    {
        var clients = await SendAdminAsync<JsonArray>(HttpMethod.Get, $"{RealmAdminPath}/clients?clientId=skycamp-web", null, cancellationToken);
        var client = clients!.Single()!.AsObject();

        client["directAccessGrantsEnabled"] = true;
        await SendAdminAsync<JsonNode>(HttpMethod.Put, $"{RealmAdminPath}/clients/{client["id"]}", client, cancellationToken);

        return await GetTokenAsync("skycamp", new()
        {
            ["grant_type"] = "password",
            ["client_id"] = "skycamp-web",
            ["client_secret"] = webClientSecret,
            ["username"] = userName,
            ["password"] = $"{userName}-dev-password"
        }, cancellationToken);
    }

    public Task SetAccessTokenLifespanAsync(int seconds, CancellationToken cancellationToken) =>
        SendAdminAsync<JsonNode>(HttpMethod.Put, RealmAdminPath, new JsonObject { ["accessTokenLifespan"] = seconds }, cancellationToken);

    public void Dispose() => http.Dispose();

    private async Task<T?> SendAdminAsync<T>(HttpMethod method, string path, JsonNode? body, CancellationToken cancellationToken)
        where T : JsonNode
    {
        var token = await GetTokenAsync("master", new()
        {
            ["grant_type"] = "password",
            ["client_id"] = "admin-cli",
            ["username"] = "admin",
            ["password"] = adminPassword
        }, cancellationToken);

        using var request = new HttpRequestMessage(method, path)
        {
            Content = body is null ? null : JsonContent.Create(body)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        return method == HttpMethod.Get ? await response.Content.ReadFromJsonAsync<T>(cancellationToken) : null;
    }

    private async Task<string> GetTokenAsync(string realm, Dictionary<string, string> form, CancellationToken cancellationToken)
    {
        using var content = new FormUrlEncodedContent(form);
        using var response = await http.PostAsync($"/realms/{realm}/protocol/openid-connect/token", content, cancellationToken);
        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadFromJsonAsync<JsonObject>(cancellationToken);

        return json!["access_token"]!.GetValue<string>();
    }
}
