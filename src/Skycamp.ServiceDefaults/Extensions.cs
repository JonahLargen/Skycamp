using Destructurama;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using Polly;
using Serilog;
using Serilog.Extensions.Logging;
using System.Globalization;

namespace Microsoft.Extensions.Hosting;

public static class Extensions
{
    private const string HealthEndpointPath = "/health";
    private const string AlivenessEndpointPath = "/alive";

    public static TBuilder AddServiceDefaults<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        var loggerConfiguration = new LoggerConfiguration()
            // The Logging section of the configuration filters before anything gets here.
            .MinimumLevel.Verbose()
            .Enrich.FromLogContext()
            .Destructure.UsingAttributes()
            .WriteTo.Console(
                outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {TraceId}{NewLine}{Exception}",
                formatProvider: CultureInfo.InvariantCulture);

        var otlpEndpoint = builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"];

        if (!string.IsNullOrWhiteSpace(otlpEndpoint))
        {
            loggerConfiguration.WriteTo.OpenTelemetry(otlpEndpoint);
        }

        // Added as a plain provider. The AddSerilog methods bypass the Logging section.
        builder.Logging.ClearProviders();
        builder.Logging.AddProvider(new SerilogLoggerProvider(loggerConfiguration.CreateLogger(), dispose: true));

        builder.ConfigureOpenTelemetry();

        builder.AddDefaultHealthChecks();

        builder.Services.AddServiceDiscovery();

        builder.Services.ConfigureHttpClientDefaults(http =>
        {
            http.AddStandardResilienceHandler(RetryOnlyRepeatableRequests);
            http.AddServiceDiscovery();
        });

        return builder;
    }

    // A request whose answer was lost may have been carried out. Sending it again would toggle back what it toggled.
    private static void RetryOnlyRepeatableRequests(HttpStandardResilienceOptions options)
    {
        var shouldRetry = options.Retry.ShouldHandle;

        options.Retry.ShouldHandle = arguments =>
            arguments.Context.GetRequestMessage() is { } request && IsRepeatable(request) ? shouldRetry(arguments) : ValueTask.FromResult(false);
    }

    private static bool IsRepeatable(HttpRequestMessage request) =>
        request.Method == HttpMethod.Get || request.Method == HttpMethod.Head || request.Headers.Contains("Idempotency-Key");

    public static TBuilder ConfigureOpenTelemetry<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        var useOtlpExporter = !string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]);

        builder.Services.AddOpenTelemetry()
            .WithMetrics(metrics =>
            {
                metrics.AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentation();

                if (useOtlpExporter)
                {
                    metrics.AddOtlpExporter();
                }
            })
            .WithTracing(tracing =>
            {
                // A caller's decision wins, so that a trace is either complete or absent.
                tracing.SetSampler(new ParentBasedSampler(new TraceIdRatioBasedSampler(GetSampleRatio(builder))))
                    .AddSource(builder.Environment.ApplicationName)
                    .AddAspNetCoreInstrumentation(tracing =>
                        tracing.Filter = context =>
                            !context.Request.Path.StartsWithSegments(HealthEndpointPath)
                            && !context.Request.Path.StartsWithSegments(AlivenessEndpointPath)
                    )
                    .AddHttpClientInstrumentation()
                    // Covers EF Core as well.
                    .AddSqlClientInstrumentation();

                if (useOtlpExporter)
                {
                    tracing.AddOtlpExporter();
                }
            });

        return builder;
    }

    private static double GetSampleRatio(IHostApplicationBuilder builder)
    {
        var ratio = builder.Configuration.GetValue("Telemetry:TraceSampleRatio", 1.0);

        return ratio is >= 0 and <= 1
            ? ratio
            : throw new InvalidOperationException("Telemetry:TraceSampleRatio must be between 0 and 1.");
    }

    public static TBuilder AddDefaultHealthChecks<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        builder.Services.AddHealthChecks()
            .AddCheck("self", () => HealthCheckResult.Healthy(), ["live"]);

        return builder;
    }

    public static WebApplication MapDefaultEndpoints(this WebApplication app)
    {
        // Orchestrators probe these in every environment. The response is the overall status and nothing else.
        // Readiness: all checks, so that traffic stays away while a dependency the service cannot do without is down.
        app.MapHealthChecks(HealthEndpointPath).AllowAnonymous();

        // Liveness: the process itself only. Restarting it does not bring back a dependency.
        app.MapHealthChecks(AlivenessEndpointPath, new HealthCheckOptions
        {
            Predicate = r => r.Tags.Contains("live")
        }).AllowAnonymous();

        return app;
    }
}
