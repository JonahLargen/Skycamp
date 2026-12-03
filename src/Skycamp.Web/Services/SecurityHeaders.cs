using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Options;
using Skycamp.Web.Authentication;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace Skycamp.Web.Services;

public static class SecurityHeaders
{
    // Runs before anything that could respond, and sets the headers when the response starts because error handling clears earlier ones.
    public static WebApplication UseSecurityHeaders(this WebApplication app)
    {
        var authority = app.Services.GetRequiredService<IOptions<IdentityProviderOptions>>().Value.Authority;
        var identityProvider = new Uri(authority).GetLeftPart(UriPartial.Authority);
        var isDevelopment = app.Environment.IsDevelopment();
        var importMapHashes = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);

        app.Use((context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers.XContentTypeOptions = "nosniff";
                headers.XFrameOptions = "DENY";
                headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                headers["Permissions-Policy"] = "camera=(), geolocation=(), microphone=()";
                headers["Cross-Origin-Opener-Policy"] = "same-origin";

                // The import map is the only inline script. Browsers hash it with normalized line endings.
                var importMap = context.GetEndpoint()?.Metadata.GetMetadata<ImportMapDefinition>()?.ToString().ReplaceLineEndings("\n");
                var importMapSource = importMap is null ? "" : $" {importMapHashes.GetOrAdd(importMap, Hash)}";

                headers.ContentSecurityPolicy = Policy(importMapSource, identityProvider, isDevelopment);

                return Task.CompletedTask;
            });

            return next(context);
        });

        return app;
    }

    // The Fluent components set style attributes and add empty object elements to notice size changes. Avatars come from
    // other sites. Signing out posts a form that redirects to the identity provider. dotnet watch connects to a port of
    // its own.
    private static string Policy(string importMapSource, string identityProvider, bool isDevelopment) => string.Join(
        "; ",
        "default-src 'self'",
        $"script-src 'self'{importMapSource}",
        "style-src 'self' 'unsafe-inline'",
        "img-src 'self' data: https:",
        $"connect-src 'self'{(isDevelopment ? " ws://localhost:* wss://localhost:*" : "")}",
        $"form-action 'self' {identityProvider}",
        "object-src 'self'",
        "base-uri 'self'",
        "frame-ancestors 'none'");

    private static string Hash(string script) => $"'sha256-{Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(script)))}'";
}
