using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.StackExchangeRedis;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using StackExchange.Redis;
using System.Security.Claims;

namespace Skycamp.Web.Authentication;

public static class AuthenticationExtensions
{
    public const string LoginPath = "/login";
    public const string ReturnUrlParameter = "redirectUri";

    // Call after the Redis connection and the Razor components are registered.
    public static IHostApplicationBuilder AddSkycampAuthentication(this IHostApplicationBuilder builder)
    {
        var services = builder.Services;

        services.AddOptions<IdentityProviderOptions>()
            .BindConfiguration(IdentityProviderOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddDataProtection()
            .SetApplicationName("skycamp-web")
            .ProtectKeysAtRest(builder);
        services.AddOptions<KeyManagementOptions>()
            .Configure<IConnectionMultiplexer>((options, redis) =>
                options.XmlRepository = new RedisXmlRepository(() => redis.GetDatabase(), "skycamp:data-protection"));

        services.AddSingleton<RedisUserSessionStore>();
        services.AddSingleton<IUserSessionStore>(sp => sp.GetRequiredService<RedisUserSessionStore>());
        services.AddSingleton<ITokenEndpointClient, TokenEndpointClient>();
        services.AddSingleton<ServiceTokenProvider>();
        services.AddSingleton<UserTokenService>();
        services.AddScoped<CurrentUserTokenAccessor>();
        services.AddScoped<AuthenticationStateProvider, SessionAuthenticationStateProvider>();
        services.AddScoped<SessionCookieEvents>();
        services.AddScoped<UserSyncEvents>();
        services.AddCascadingAuthenticationState();

        services
            .AddAuthentication(options =>
            {
                options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                options.DefaultSignOutScheme = OpenIdConnectDefaults.AuthenticationScheme;
            })
            .AddCookie()
            .AddOpenIdConnect();

        services.AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
            .Configure<RedisUserSessionStore, IOptions<IdentityProviderOptions>>((cookie, store, options) =>
            {
                cookie.Cookie.Name = "skycamp.session";
                cookie.Cookie.SameSite = SameSiteMode.Lax;
                cookie.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
                    ? CookieSecurePolicy.SameAsRequest
                    : CookieSecurePolicy.Always;
                cookie.LoginPath = LoginPath;
                cookie.ReturnUrlParameter = ReturnUrlParameter;
                cookie.ExpireTimeSpan = options.Value.SessionLifetime;
                cookie.SessionStore = store;
                cookie.EventsType = typeof(SessionCookieEvents);

                // Sliding renewal writes back the ticket read at the start of the request, which can overwrite tokens
                // that another request has refreshed in the meantime.
                cookie.SlidingExpiration = false;
            });

        services.AddOptions<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme)
            .Configure<IOptions<IdentityProviderOptions>>((oidc, options) => Configure(oidc, options.Value));

        return builder;
    }

    private static void Configure(OpenIdConnectOptions oidc, IdentityProviderOptions options)
    {
        oidc.Authority = options.Authority;
        oidc.ClientId = options.ClientId;
        oidc.ClientSecret = options.ClientSecret;
        oidc.RequireHttpsMetadata = options.RequireHttpsMetadata;
        oidc.SignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        oidc.ResponseType = OpenIdConnectResponseType.Code;
        oidc.UsePkce = true;
        oidc.SaveTokens = true;
        oidc.MapInboundClaims = false;
        oidc.GetClaimsFromUserInfoEndpoint = false;
        oidc.AccessDeniedPath = "/";
        oidc.BackchannelTimeout = TimeSpan.FromSeconds(15);
        oidc.EventsType = typeof(UserSyncEvents);

        // The query response mode arrives as a top-level GET, so the correlation cookies can stay SameSite=Lax and the
        // flow also works over plain HTTP on localhost.
        oidc.ResponseMode = OpenIdConnectResponseMode.Query;
        oidc.CorrelationCookie.SameSite = SameSiteMode.Lax;
        oidc.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        oidc.NonceCookie.SameSite = SameSiteMode.Lax;
        oidc.NonceCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;

        oidc.Scope.Clear();

        foreach (var scope in options.Scope.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            oidc.Scope.Add(scope);
        }

        oidc.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            NameClaimType = "name",
            RoleClaimType = ClaimTypes.Role
        };
    }
}
