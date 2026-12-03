using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Skycamp.ApiService.IntegrationTests.Infrastructure;
using System.Net;

namespace Skycamp.ApiService.IntegrationTests;

public sealed class TrustedProxyTests(ApiFixture fixture) : ApiTest(fixture)
{
    private const string Proxy = "10.1.2.3";

    [Theory]
    [InlineData(Proxy, HttpStatusCode.Unauthorized)]
    [InlineData("10.9.9.9", HttpStatusCode.TooManyRequests)]
    public async Task Clients_behind_a_trusted_proxy_are_limited_one_by_one(string remote, HttpStatusCode expectedForOther)
    {
        await using var factory = CreateFactory(remote, ("TrustedProxies:Enabled", "true"), ("TrustedProxies:Networks:0", "10.1.0.0/16"));
        using var client = factory.CreateClient();

        Assert.Equal(expectedForOther, await ExhaustThenTryOtherAsync(client));
    }

    [Fact]
    public async Task Forwarded_addresses_are_ignored_by_default()
    {
        await using var factory = CreateFactory(IPAddress.Loopback.ToString());
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.TooManyRequests, await ExhaustThenTryOtherAsync(client));
    }

    // The entry next to last was sent by the client.
    [Fact]
    public async Task Client_cannot_put_an_address_in_front_of_the_proxy()
    {
        await using var factory = CreateFactory(Proxy, ("TrustedProxies:Enabled", "true"), ("TrustedProxies:Addresses:0", Proxy));
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.TooManyRequests, await ExhaustThenTryOtherAsync(client, "198.51.100.1, 203.0.113.1", "198.51.100.2, 203.0.113.1"));
    }

    [Theory]
    [InlineData("TrustedProxies:Hops", "2")]
    [InlineData("TrustedProxies:Addresses:0", "proxy")]
    [InlineData("TrustedProxies:Networks:0", "10.0.0.0")]
    [InlineData("TrustedProxies:Networks:0", "0.0.0.0/0")]
    [InlineData("TrustedProxies:Networks:0", "::/0")]
    public async Task Configuration_that_names_no_proxies_stops_the_start(string key, string value)
    {
        await using var factory = CreateFactory(Proxy, ("TrustedProxies:Enabled", "true"), (key, value));

        Assert.Throws<OptionsValidationException>(() => factory.Server);
    }

    private static async Task<HttpStatusCode> ExhaustThenTryOtherAsync(HttpClient client, string first = "203.0.113.1", string other = "203.0.113.2")
    {
        var attempts = 0;

        while (await SendAsync(client, first) != HttpStatusCode.TooManyRequests)
        {
            Assert.InRange(++attempts, 1, 100);
        }

        return await SendAsync(client, other);
    }

    private static async Task<HttpStatusCode> SendAsync(HttpClient client, string forwardedFor)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/projectmanagement/workspaces/v1");
        request.Headers.Add("X-Forwarded-For", forwardedFor);
        using var response = await client.SendAsync(request, Ct);

        return response.StatusCode;
    }

    // Tokens come back once per second, so the burst is far above what a slow run could get back in between.
    private ApiFactory CreateFactory(string remote, params (string Key, string Value)[] settings) => Fixture.CreateFactory(
        configure: services => services.AddSingleton<IStartupFilter>(new RemoteAddress(IPAddress.Parse(remote))),
        settings: new Dictionary<string, string>(settings.Select(s => KeyValuePair.Create(s.Key, s.Value)))
        {
            ["Operations:RateLimitBurst"] = "20",
            ["Operations:RateLimitPerSecond"] = "1"
        });

    // The test server has no connection.
    private sealed class RemoteAddress(IPAddress address) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, rest) =>
            {
                context.Connection.RemoteIpAddress = address;

                return rest(context);
            });
            next(app);
        };
    }
}
