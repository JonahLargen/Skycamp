using Azure.Messaging.ServiceBus;
using Hangfire;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Serilog;
using Serilog.Events;
using Skycamp.ApiService.Data;
using System.Globalization;
using System.Reflection;

namespace Skycamp.ApiService.IntegrationTests.Infrastructure;

public sealed class ApiFactory(string connectionString, string redis, Action<IServiceCollection>? configure = null, Dictionary<string, string>? settings = null) : WebApplicationFactory<Program>
{
    public FakeServiceBusClient ServiceBus { get; } = new();

    public SaveInterference Interference { get; } = new(connectionString);

    public CommandRecorder Recorder { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Any environment other than Development keeps the host from loading user secrets.
        builder.UseEnvironment("Testing");
        builder.UseDefaultServiceProvider(options =>
        {
            options.ValidateScopes = true;
            options.ValidateOnBuild = true;
        });

        builder.UseSetting("ConnectionStrings:sqldb", connectionString);
        builder.UseSetting("ConnectionStrings:cache", redis);
        builder.UseSetting("DataProtection:CertificatePath", TestCertificate.Path);
        // The tests send far more than one user would.
        builder.UseSetting("Operations:RateLimitBurst", "1000000");

        foreach (var (key, value) in settings ?? [])
        {
            builder.UseSetting(key, value);
        }

        builder.UseSetting("ConnectionStrings:sbemulatorns", "Endpoint=sb://localhost;SharedAccessKeyName=test;SharedAccessKey=test");
        builder.UseSetting("Authentication:Authority", "https://identity.example.test");
        builder.UseSetting("Authentication:Audience", "skycamp-api");

        builder.ConfigureTestServices(services =>
        {
            RemoveBackgroundWork(services);

            services.RemoveAll<ServiceBusClient>();
            services.AddSingleton<ServiceBusClient>(ServiceBus);

            services.ConfigureDbContext<ApplicationDbContext>(options => options.AddInterceptors(Interference, Recorder));

            services.AddAuthentication(options =>
                {
                    options.DefaultScheme = TestAuthHandler.SchemeName;
                    options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                    options.DefaultChallengeScheme = TestAuthHandler.SchemeName;
                    options.DefaultForbidScheme = TestAuthHandler.SchemeName;
                })
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, null);

            services.AddSerilog(new LoggerConfiguration()
                .MinimumLevel.Is(LogEventLevel.Error)
                .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
                .CreateLogger());

            configure?.Invoke(services);
        });
    }

    // Drops the Service Bus subscribers and the Hangfire server. Hosted services owned by the framework stay,
    // since one of them runs the test server.
    private static void RemoveBackgroundWork(IServiceCollection services)
    {
        Assembly[] owners = [typeof(Program).Assembly, typeof(BackgroundJobServerHostedService).Assembly];

        var backgroundWork = services
            .Where(d => d.ServiceType == typeof(IHostedService)
                && owners.Contains(d.ImplementationType?.Assembly ?? d.ImplementationFactory?.Method.DeclaringType?.Assembly))
            .ToList();

        Assert.NotEmpty(backgroundWork);

        foreach (var descriptor in backgroundWork)
        {
            services.Remove(descriptor);
        }
    }
}
