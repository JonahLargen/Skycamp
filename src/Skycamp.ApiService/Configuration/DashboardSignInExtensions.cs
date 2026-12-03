using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Skycamp.ApiService.Common.Security;

namespace Skycamp.ApiService.Configuration;

// Lets a browser open the Hangfire dashboard, which cannot send the bearer token that the rest of the API expects. The
// cookie is only looked at by the dashboard and only sent to it. The client is public and uses PKCE, so the API needs
// no client secret.
public static class DashboardSignInExtensions
{
    public const string CookieScheme = "DashboardCookie";

    private const string SectionName = "DashboardSignIn";
    private const string OpenIdConnectScheme = "DashboardOpenIdConnect";

    // Returns false when no client is configured, in which case only bearer tokens open the dashboard.
    public static bool AddDashboardSignIn(this IHostApplicationBuilder builder, string path)
    {
        if (builder.Configuration[$"{SectionName}:ClientId"] is not { Length: > 0 } clientId)
        {
            return false;
        }

        builder.Services.AddAuthentication()
            .AddCookie(CookieScheme, cookie =>
            {
                cookie.Cookie.Name = "skycamp.dashboard";
                cookie.Cookie.Path = path;
                cookie.Cookie.SameSite = SameSiteMode.Lax;
                cookie.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
                cookie.ExpireTimeSpan = TimeSpan.FromHours(1);
                cookie.SlidingExpiration = false;
                cookie.ForwardChallenge = OpenIdConnectScheme;
                cookie.ForwardDefaultSelector = context => context.Request.Headers.Authorization.Count > 0 ? JwtBearerDefaults.AuthenticationScheme : null;
                cookie.Events.OnRedirectToAccessDenied = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;

                    return Task.CompletedTask;
                };
            })
            .AddOpenIdConnect(OpenIdConnectScheme, oidc =>
            {
                oidc.SignInScheme = CookieScheme;
                oidc.ClientId = clientId;
                oidc.CallbackPath = $"{path}/signin-oidc";
                oidc.ResponseType = OpenIdConnectResponseType.Code;
                oidc.ResponseMode = OpenIdConnectResponseMode.Query;
                oidc.UsePkce = true;
                oidc.MapInboundClaims = false;
                oidc.GetClaimsFromUserInfoEndpoint = false;
                oidc.CorrelationCookie.SameSite = SameSiteMode.Lax;
                oidc.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                oidc.NonceCookie.SameSite = SameSiteMode.Lax;
                oidc.NonceCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                oidc.Scope.Clear();
                oidc.Scope.Add("openid");
            });

        builder.Services.AddOptions<OpenIdConnectOptions>(OpenIdConnectScheme)
            .Configure<IOptions<ApiAuthenticationOptions>>((oidc, options) =>
            {
                oidc.Authority = options.Value.Authority;
                oidc.RequireHttpsMetadata = options.Value.RequireHttpsMetadata;
                oidc.TokenValidationParameters.NameClaimType = "sub";
                oidc.TokenValidationParameters.RoleClaimType = options.Value.RoleClaimType;
            });

        return true;
    }
}
