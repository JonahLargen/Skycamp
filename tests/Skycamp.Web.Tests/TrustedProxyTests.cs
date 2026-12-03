using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Skycamp.Web.Tests;

public sealed class TrustedProxyTests : IDisposable
{
    private const string Proxy = "10.1.2.3";

    private static readonly string[] _required = ["ClientId", "ClientSecret", "ServiceClientId", "ServiceClientSecret", "LoginProvider", "Audience"];

    private readonly string _certificate = Path.Combine(AppContext.BaseDirectory, $"{Guid.NewGuid():N}.pfx");

    public TrustedProxyTests()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=test", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddYears(200));
        File.WriteAllBytes(_certificate, certificate.Export(X509ContentType.Pfx));
    }

    public void Dispose() => File.Delete(_certificate);

    [Theory]
    [InlineData("true", Proxy, "https", HttpStatusCode.OK)]
    [InlineData("true", Proxy, "http", HttpStatusCode.TemporaryRedirect)]
    [InlineData("true", "10.9.9.9", "https", HttpStatusCode.TemporaryRedirect)]
    [InlineData("false", Proxy, "https", HttpStatusCode.TemporaryRedirect)]
    [InlineData("false", "127.0.0.1", "https", HttpStatusCode.TemporaryRedirect)]
    public async Task Only_a_trusted_proxy_decides_about_the_scheme(string enabled, string remote, string scheme, HttpStatusCode expected)
    {
        await using var factory = CreateFactory(enabled, remote);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var request = new HttpRequestMessage(HttpMethod.Get, "/alive");
        request.Headers.Add("X-Forwarded-Proto", scheme);
        request.Headers.Add("X-Forwarded-For", "203.0.113.1");

        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(expected, response.StatusCode);
    }

    private WebApplicationFactory<Program> CreateFactory(string enabled, string remote) => new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
    {
        // Any environment other than Development keeps the host from loading user secrets.
        builder.UseEnvironment("Testing");
        builder.UseSetting("TrustedProxies:Enabled", enabled);
        builder.UseSetting("TrustedProxies:Addresses:0", Proxy);
        builder.UseSetting("HTTPS_PORT", "443");
        builder.UseSetting("ConnectionStrings:cache", "127.0.0.1:1,abortConnect=false,connectTimeout=200,syncTimeout=200,asyncTimeout=200");
        builder.UseSetting("DataProtection:CertificatePath", _certificate);

        foreach (var name in _required)
        {
            builder.UseSetting($"Authentication:{name}", "test");
        }

        builder.UseSetting("Authentication:Authority", "https://identity.example.test");
        builder.ConfigureTestServices(services => services.AddSingleton<IStartupFilter>(new RemoteAddress(IPAddress.Parse(remote))));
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
