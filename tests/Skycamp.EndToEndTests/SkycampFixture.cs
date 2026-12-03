using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;
using System.Security.Cryptography;

[assembly: AssemblyFixture(typeof(Skycamp.EndToEndTests.SkycampFixture))]

namespace Skycamp.EndToEndTests;

// Starts the whole application once, without data volumes and with throwaway secrets.
public sealed class SkycampFixture : IAsyncLifetime
{
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromMinutes(8);

    private readonly string _webClientSecret = RandomNumberGenerator.GetHexString(32);
    private readonly string _userSyncClientSecret = RandomNumberGenerator.GetHexString(32);
    private readonly string _keycloakAdminPassword = RandomNumberGenerator.GetHexString(32);

    private DistributedApplication _app = null!;
    private IPlaywright _playwright = null!;
    private IBrowser _browser = null!;

    public Uri WebAddress { get; private set; } = null!;

    public KeycloakClient Keycloak { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(StartupTimeout);

        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Skycamp_AppHost>(
            [
                // Plain HTTP, so that the run does not depend on a trusted development certificate.
                "--DOTNET_LAUNCH_PROFILE=http",
                "--PersistData=false",
                $"--Parameters:sqldb-password=Aa1-{RandomNumberGenerator.GetHexString(32)}",
                $"--Parameters:cache-password={RandomNumberGenerator.GetHexString(32)}",
                $"--Parameters:web-client-secret={_webClientSecret}",
                $"--Parameters:user-sync-client-secret={_userSyncClientSecret}",
                $"--Parameters:keycloak-admin-password={_keycloakAdminPassword}"
            ],
            timeout.Token);

        builder.Services.AddLogging(logging => logging.AddFilter("Aspire.", LogLevel.Warning));

        _app = await builder.BuildAsync(timeout.Token);
        await _app.StartAsync(timeout.Token);
        await _app.ResourceNotifications.WaitForResourceHealthyAsync("webfrontend", timeout.Token);

        WebAddress = _app.GetEndpoint("webfrontend", HasHttpsEndpoint() ? "https" : "http");
        Keycloak = new KeycloakClient(
            new HttpClient { BaseAddress = _app.GetEndpoint("keycloak", "http") },
            _keycloakAdminPassword,
            _webClientSecret,
            _userSyncClientSecret);

        _playwright = await Playwright.CreateAsync();

        // Uses the installed Chrome, which spares a separate browser download.
        _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Channel = "chrome" });
    }

    public Uri ApiAddress => _app.GetEndpoint("apiservice", "http");

    public HttpClient CreateApiClient() => _app.CreateHttpClient("apiservice", "http");

    public async Task<int> CountIdempotentRequestsAsync(string responseContains, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(await _app.GetConnectionStringAsync("database", cancellationToken));
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM messaging.IdempotentRequests WHERE CHARINDEX(@text, Response) > 0";
        command.Parameters.AddWithValue("@text", responseContains);

        return (int)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    public async Task<IBrowserContext> NewBrowserContextAsync()
    {
        var context = await _browser.NewContextAsync(new BrowserNewContextOptions
        {
            BaseURL = WebAddress.ToString(),
            IgnoreHTTPSErrors = true
        });
        context.SetDefaultTimeout(30_000);

        return context;
    }

    public async ValueTask DisposeAsync()
    {
        if (_browser is not null)
        {
            await _browser.DisposeAsync();
        }

        _playwright?.Dispose();
        Keycloak?.Dispose();

        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }

    private bool HasHttpsEndpoint() => _app.Services.GetRequiredService<DistributedApplicationModel>().Resources
        .Single(r => r.Name == "webfrontend")
        .Annotations.OfType<EndpointAnnotation>()
        .Any(e => e.Name == "https");
}
