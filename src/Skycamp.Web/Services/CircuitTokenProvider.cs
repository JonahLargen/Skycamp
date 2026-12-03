using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Components.Server.Circuits;

namespace Skycamp.Web.Services;

public interface ICircuitTokenProvider
{
    Task<string?> GetAccessTokenAsync();
}

// The request that opens the circuit is the last one that carries the authentication cookie, so the token is read then.
// It is not refreshed. Once it expires the hub closes the connection and the page has to be reloaded.
public sealed class CircuitTokenProvider(IHttpContextAccessor httpContextAccessor) : CircuitHandler, ICircuitTokenProvider
{
    private string? _accessToken;

    public override async Task OnCircuitOpenedAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        if (httpContextAccessor.HttpContext is { } httpContext)
        {
            _accessToken = await httpContext.GetTokenAsync("access_token");
        }
    }

    public Task<string?> GetAccessTokenAsync() => Task.FromResult(_accessToken);
}

public static class CircuitTokenProviderExtensions
{
    public static IServiceCollection AddCircuitTokenProvider(this IServiceCollection services)
    {
        services.AddScoped<CircuitTokenProvider>();
        services.AddScoped<ICircuitTokenProvider>(provider => provider.GetRequiredService<CircuitTokenProvider>());
        services.AddScoped<CircuitHandler>(provider => provider.GetRequiredService<CircuitTokenProvider>());

        return services;
    }
}
