using Microsoft.AspNetCore.Authentication;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using System.Globalization;

namespace Skycamp.Web.Authentication;

public sealed partial class UserTokenService(
    IUserSessionStore sessions,
    ITokenEndpointClient tokenEndpoint,
    TimeProvider timeProvider,
    ILogger<UserTokenService> logger)
{
    private const string ExpiresAtTokenName = "expires_at";
    private static readonly TimeSpan _refreshMargin = TimeSpan.FromMinutes(1);

    // Returns null when the session has ended.
    public async Task<string?> GetAccessTokenAsync(string sessionKey, CancellationToken cancellationToken)
    {
        var ticket = await sessions.FindAsync(sessionKey, cancellationToken);

        if (ticket is null || !NeedsRefresh(ticket.Properties))
        {
            return ticket?.Properties.GetTokenValue(OpenIdConnectParameterNames.AccessToken);
        }

        // Refresh tokens are single use. A second request with the same one makes the identity provider end the session.
        await using var refreshLock = await sessions.AcquireRefreshLockAsync(sessionKey, cancellationToken);

        ticket = await sessions.FindAsync(sessionKey, cancellationToken);

        if (ticket is null || !NeedsRefresh(ticket.Properties))
        {
            return ticket?.Properties.GetTokenValue(OpenIdConnectParameterNames.AccessToken);
        }

        return await RefreshAsync(sessionKey, ticket, cancellationToken);
    }

    public bool NeedsRefresh(AuthenticationProperties properties) =>
        GetExpiry(properties) - _refreshMargin <= timeProvider.GetUtcNow();

    private async Task<string?> RefreshAsync(string sessionKey, AuthenticationTicket ticket, CancellationToken cancellationToken)
    {
        var refreshToken = ticket.Properties.GetTokenValue(OpenIdConnectParameterNames.RefreshToken);

        if (refreshToken is null)
        {
            if (GetExpiry(ticket.Properties) > timeProvider.GetUtcNow())
            {
                return ticket.Properties.GetTokenValue(OpenIdConnectParameterNames.AccessToken);
            }

            await sessions.RemoveAsync(sessionKey, cancellationToken);
            return null;
        }

        // Not cancellable: once the request is sent the old refresh token may be spent, so the new one has to be stored.
        var response = await tokenEndpoint.RefreshAsync(refreshToken, CancellationToken.None);

        if (response is null)
        {
            LogRefreshRejected();
            await sessions.RemoveAsync(sessionKey, CancellationToken.None);
            return null;
        }

        ticket.Properties.StoreTokens(
        [
            Token(OpenIdConnectParameterNames.AccessToken, response.AccessToken),
            Token(OpenIdConnectParameterNames.RefreshToken, response.RefreshToken ?? refreshToken),
            Token(
                OpenIdConnectParameterNames.IdToken,
                response.IdToken ?? ticket.Properties.GetTokenValue(OpenIdConnectParameterNames.IdToken) ?? ""),
            Token(
                ExpiresAtTokenName,
                timeProvider.GetUtcNow().AddSeconds(response.ExpiresIn).ToString("o", CultureInfo.InvariantCulture))
        ]);

        await sessions.ReplaceAsync(sessionKey, ticket, CancellationToken.None);

        return response.AccessToken;
    }

    private static AuthenticationToken Token(string name, string value) => new() { Name = name, Value = value };

    private static DateTimeOffset GetExpiry(AuthenticationProperties properties) =>
        DateTimeOffset.TryParse(
            properties.GetTokenValue(ExpiresAtTokenName),
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind,
            out var expiry)
            ? expiry
            : DateTimeOffset.MinValue;

    [LoggerMessage(LogLevel.Information, "The identity provider rejected the refresh token. The session has ended")]
    private partial void LogRefreshRejected();
}
