using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;

namespace Skycamp.Web.Authentication;

// A circuit outlives the request that authenticated it, so it has to notice by itself when the session ends.
public sealed partial class SessionAuthenticationStateProvider(UserTokenService tokens, ILoggerFactory loggerFactory)
    : RevalidatingServerAuthenticationStateProvider(loggerFactory)
{
    private readonly ILogger _logger = loggerFactory.CreateLogger<SessionAuthenticationStateProvider>();

    protected override TimeSpan RevalidationInterval => TimeSpan.FromMinutes(1);

    protected override async Task<bool> ValidateAuthenticationStateAsync(
        AuthenticationState authenticationState,
        CancellationToken cancellationToken)
    {
        if (authenticationState.User.GetSessionKey() is not { } sessionKey)
        {
            return false;
        }

        try
        {
            return await tokens.GetAccessTokenAsync(sessionKey, cancellationToken) is not null;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // An unreachable identity provider or Redis says nothing about the session.
            LogRevalidationFailed(exception);
            return true;
        }
    }

    [LoggerMessage(LogLevel.Warning, "Could not revalidate the session")]
    private partial void LogRevalidationFailed(Exception exception);
}
