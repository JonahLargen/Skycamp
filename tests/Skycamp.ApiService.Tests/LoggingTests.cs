using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Skycamp.ApiService.Tests;

public sealed class LoggingTests
{
    [Fact]
    public void Levels_come_from_the_configuration()
    {
        using var host = BuildHost(("Logging:LogLevel:Default", "Debug"), ("Logging:LogLevel:Microsoft.AspNetCore", "Warning"));
        var factory = host.Services.GetRequiredService<ILoggerFactory>();

        Assert.True(factory.CreateLogger("Skycamp").IsEnabled(LogLevel.Debug));
        Assert.False(factory.CreateLogger("Microsoft.AspNetCore.Routing").IsEnabled(LogLevel.Information));
    }

    // Only Serilog masks the fields marked with [LogMasked].
    [Fact]
    public void Serilog_is_the_only_way_out()
    {
        using var host = BuildHost(("OTEL_EXPORTER_OTLP_ENDPOINT", "http://localhost:4317"));

        Assert.StartsWith("Serilog", Assert.Single(host.Services.GetServices<ILoggerProvider>()).GetType().Name, StringComparison.Ordinal);
    }

    private static IHost BuildHost(params (string Key, string Value)[] settings)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(settings.ToDictionary(s => s.Key, s => (string?)s.Value));
        builder.Logging.AddConfiguration(builder.Configuration.GetSection("Logging"));
        builder.AddServiceDefaults();

        return builder.Build();
    }
}
