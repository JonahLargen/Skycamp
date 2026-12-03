using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.ComponentModel.DataAnnotations;
using System.Net;
using IPNetwork = System.Net.IPNetwork;

namespace Microsoft.Extensions.Hosting;

public sealed class TrustedProxyOptions
{
    public const string SectionName = "TrustedProxies";

    public bool Enabled { get; set; }

    public string[] Addresses { get; set; } = [];

    // In CIDR notation.
    public string[] Networks { get; set; } = [];

    // The number of proxies in front of the application. Entries beyond it come from clients.
    [Range(1, 10)]
    public int Hops { get; set; } = 1;

    // Trusting every address would let any client choose its own.
    internal bool IsValid() => !Enabled
        || (Addresses.Length + Networks.Length > 0
            && Addresses.All(a => IPAddress.TryParse(a, out _))
            && Networks.All(n => IPNetwork.TryParse(n, out var network) && network.PrefixLength > 0));
}

public static class TrustedProxyExtensions
{
    public static IHostApplicationBuilder AddTrustedProxies(this IHostApplicationBuilder builder)
    {
        builder.Services.AddOptions<TrustedProxyOptions>()
            .BindConfiguration(TrustedProxyOptions.SectionName)
            .ValidateDataAnnotations()
            .Validate(
                options => options.IsValid(),
                $"{TrustedProxyOptions.SectionName} must list the addresses or networks of the proxies, and no network that contains every address.")
            .ValidateOnStart();

        builder.Services.AddOptions<ForwardedHeadersOptions>()
            .Configure<IOptions<TrustedProxyOptions>>((forwarded, trusted) =>
            {
                if (!trusted.Value.Enabled)
                {
                    return;
                }

                forwarded.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                forwarded.ForwardLimit = trusted.Value.Hops;

                // Loopback is trusted by default.
                forwarded.KnownProxies.Clear();
                forwarded.KnownIPNetworks.Clear();

                foreach (var address in trusted.Value.Addresses)
                {
                    forwarded.KnownProxies.Add(IPAddress.Parse(address));
                }

                foreach (var network in trusted.Value.Networks)
                {
                    forwarded.KnownIPNetworks.Add(IPNetwork.Parse(network));
                }
            });

        return builder;
    }

    // Goes before everything that looks at the scheme or the address of the client.
    public static WebApplication UseTrustedProxies(this WebApplication app)
    {
        if (app.Services.GetRequiredService<IOptions<TrustedProxyOptions>>().Value.Enabled)
        {
            app.UseForwardedHeaders();
        }

        return app;
    }
}
