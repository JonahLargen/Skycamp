using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using System.Text.Encodings.Web;

namespace Skycamp.ApiService.IntegrationTests.Infrastructure;

// Replaces token validation only. The claims match what the API reads from an access token, so the
// endpoint policies run unchanged.
public sealed class TestAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Test";
    public const string SubjectHeader = "X-Test-Subject";
    public const string RoleHeader = "X-Test-Role";

    private const string RoleClaimType = "https://api.skycamp.com/roles";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(SubjectHeader, out var subject))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var identity = new ClaimsIdentity(SchemeName, "name", RoleClaimType);
        identity.AddClaim(new Claim("sub", subject.ToString()));

        foreach (var role in Request.Headers[RoleHeader])
        {
            identity.AddClaim(new Claim(RoleClaimType, role!));
        }

        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }
}
