using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Skycamp.Web.Authentication;

public sealed partial class SessionCookieEvents(UserTokenService tokens, ILogger<SessionCookieEvents> logger) : CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        if (!tokens.NeedsRefresh(context.Properties) || context.Principal?.GetSessionKey() is not { } sessionKey)
        {
            return;
        }

        string? accessToken;

        try
        {
            accessToken = await tokens.GetAccessTokenAsync(sessionKey, context.HttpContext.RequestAborted);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Without a token the API still refuses the user, so an outage does not need to end the session.
            LogRefreshFailed(exception);
            return;
        }

        if (accessToken is null)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
    }

    [LoggerMessage(LogLevel.Warning, "Could not refresh the session tokens")]
    private partial void LogRefreshFailed(Exception exception);
}
