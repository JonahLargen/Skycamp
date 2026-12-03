using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using System.Net;
using System.Text.Json;

namespace Skycamp.Web.Authentication;

public interface ITokenEndpointClient
{
    Task<TokenResponse> RequestClientCredentialsAsync(CancellationToken cancellationToken);

    // Returns null when the identity provider rejected the refresh token.
    Task<TokenResponse?> RefreshAsync(string refreshToken, CancellationToken cancellationToken);
}

// Sends through the OpenID Connect backchannel instead of IHttpClientFactory because the default resilience handler
// would replay a refresh token that the identity provider has already rotated.
public sealed class TokenEndpointClient(
    IOptionsMonitor<OpenIdConnectOptions> oidcOptions,
    IOptions<IdentityProviderOptions> options) : ITokenEndpointClient
{
    public async Task<TokenResponse> RequestClientCredentialsAsync(CancellationToken cancellationToken)
    {
        using var response = await SendAsync(
            new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = options.Value.ServiceClientId,
                ["client_secret"] = options.Value.ServiceClientSecret,
                ["audience"] = options.Value.Audience
            },
            cancellationToken);

        return await ReadAsync(response, cancellationToken);
    }

    public async Task<TokenResponse?> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(
            new Dictionary<string, string>
            {
                ["grant_type"] = "refresh_token",
                ["client_id"] = options.Value.ClientId,
                ["client_secret"] = options.Value.ClientSecret,
                ["refresh_token"] = refreshToken
            },
            cancellationToken);

        if (response.StatusCode == HttpStatusCode.BadRequest && await IsInvalidGrantAsync(response, cancellationToken))
        {
            return null;
        }

        return await ReadAsync(response, cancellationToken);
    }

    private async Task<HttpResponseMessage> SendAsync(Dictionary<string, string> form, CancellationToken cancellationToken)
    {
        var oidc = oidcOptions.Get(OpenIdConnectDefaults.AuthenticationScheme);
        var configuration = await oidc.ConfigurationManager!.GetConfigurationAsync(cancellationToken);

        using var content = new FormUrlEncodedContent(form);

        return await oidc.Backchannel.PostAsync(configuration.TokenEndpoint, content, cancellationToken);
    }

    private static async Task<TokenResponse> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken)
            ?? throw new JsonException("The token endpoint returned an empty response.");
    }

    private static async Task<bool> IsInvalidGrantAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var error = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);

            return error.TryGetProperty("error", out var code) && code.GetString() == "invalid_grant";
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
