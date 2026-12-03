using Microsoft.AspNetCore.Components.Authorization;

namespace Skycamp.Web.Authentication;

// Scoped. Works while prerendering and inside interactive circuits, where there is no HttpContext.
public sealed class CurrentUserTokenAccessor(AuthenticationStateProvider authenticationState, UserTokenService tokens)
{
    public async Task<string?> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        var state = await authenticationState.GetAuthenticationStateAsync();

        return state.User.GetSessionKey() is { } sessionKey
            ? await tokens.GetAccessTokenAsync(sessionKey, cancellationToken)
            : null;
    }
}
