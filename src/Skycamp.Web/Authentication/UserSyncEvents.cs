using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Skycamp.Web.Api.Users;
using System.Security.Claims;

namespace Skycamp.Web.Authentication;

public sealed class UserSyncEvents(UserDirectoryApiClient apiClient, IOptions<IdentityProviderOptions> options) : OpenIdConnectEvents
{
    public override Task RedirectToIdentityProvider(RedirectContext context)
    {
        // Not part of OpenID Connect. Auth0 selects the API by this parameter and other providers ignore it.
        context.ProtocolMessage.SetParameter("audience", options.Value.Audience);

        return Task.CompletedTask;
    }

    public override async Task TokenValidated(TokenValidatedContext context)
    {
        var identity = (ClaimsIdentity)context.Principal!.Identity!;
        var subject = identity.FindFirst("sub")?.Value;

        if (string.IsNullOrWhiteSpace(subject))
        {
            context.Fail("Sub claim is missing.");
            return;
        }

        var response = await apiClient.SyncUserAsync(
            new SyncUserRequest
            {
                LoginProvider = options.Value.LoginProvider,
                ProviderKey = subject,
                Email = identity.FindFirst("email")?.Value,
                EmailVerified = identity.FindFirst("email_verified")?.Value == "true",
                DisplayName = identity.FindFirst("name")?.Value,
                AvatarUrl = identity.FindFirst("picture")?.Value
            },
            context.HttpContext.RequestAborted);

        if (!response.IsSuccess)
        {
            context.Fail($"Failed to sync user: {response.Error.Message}");
            return;
        }

        identity.AddClaim(new Claim(SessionClaims.AppUserId, response.Data.UserId));

        foreach (var role in response.Data.Roles)
        {
            identity.AddClaim(new Claim(identity.RoleClaimType, role));
        }
    }
}
