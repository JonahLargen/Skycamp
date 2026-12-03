using FastEndpoints.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;

namespace Skycamp.ApiService.Configuration;

public static class AuthenticationExtensions
{
    public static IHostApplicationBuilder AddApiAuthentication(this IHostApplicationBuilder builder)
    {
        builder.Services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._@+|";
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();

        builder.Services.AddAuthenticationJwtBearer(_ => { }, bearerOptions =>
        {
            bearerOptions.Authority = $"https://{builder.Configuration["Auth0:Domain"]}/";
            bearerOptions.Audience = builder.Configuration["Auth0:Audience"];
            bearerOptions.TokenValidationParameters = new TokenValidationParameters
            {
                NameClaimType = "name",
                RoleClaimType = "https://api.skycamp.com/roles"
            };
        });
        builder.Services.AddAuthorization();

        return builder;
    }
}
