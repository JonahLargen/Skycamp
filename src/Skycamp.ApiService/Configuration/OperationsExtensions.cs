using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Operations;
using Skycamp.ApiService.Common.Security;
using System.Globalization;
using System.Threading.RateLimiting;

namespace Skycamp.ApiService.Configuration;

public static class OperationsExtensions
{
    public const string HubPath = "/hubs";

    public const string DashboardPath = "/hangfire";
    private const string SwaggerPath = "/swagger";

    private static readonly TimeSpan _healthTimeout = TimeSpan.FromSeconds(5);

    public static IHostApplicationBuilder AddOperations(this WebApplicationBuilder builder)
    {
        var services = builder.Services;

        services.AddOptions<OperationsOptions>()
            .BindConfiguration(OperationsOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var options = builder.Configuration.GetSection(OperationsOptions.SectionName).Get<OperationsOptions>() ?? new OperationsOptions();

        builder.WebHost.ConfigureKestrel(kestrel => kestrel.Limits.MaxRequestBodySize = options.MaxRequestBodySize);

        // Status code pages turn the empty 504 and 429 responses into problem details.
        services.AddRequestTimeouts(timeouts => timeouts.DefaultPolicy = new RequestTimeoutPolicy
        {
            Timeout = options.RequestTimeout,
            TimeoutStatusCode = StatusCodes.Status504GatewayTimeout
        });

        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(PartitionFor);
            limiter.OnRejected = (context, _) =>
            {
                var delay = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter) ? retryAfter : TimeSpan.FromSeconds(1);
                var seconds = Math.Max(1, (int)Math.Ceiling(delay.TotalSeconds));
                context.HttpContext.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);

                return ValueTask.CompletedTask;
            };
        });

        // Browsers attach no credentials to this API by themselves, so a page cannot probe compressed responses.
        services.AddResponseCompression(compression =>
        {
            compression.EnableForHttps = true;
            compression.MimeTypes = [.. ResponseCompressionDefaults.MimeTypes, Problems.ContentType];
        });

        services.Configure<HostOptions>(host => host.ShutdownTimeout = options.ShutdownDelay + options.ShutdownTimeout);
        services.AddHostedService<ShutdownDelay>();

        services.AddHealthChecks()
            .AddCheck<ShutdownHealthCheck>("shutdown")
            .AddCheck<SqlHealthCheck>("sql", timeout: _healthTimeout)
            // Queries fall back to SQL, and the outbox keeps events until the broker is back.
            .AddCheck<RedisHealthCheck>("redis", HealthStatus.Degraded, timeout: _healthTimeout)
            .AddCheck<ServiceBusHealthCheck>("service-bus", HealthStatus.Degraded, timeout: _healthTimeout);

        return builder;
    }

    // Runs before anything that could respond, and sets the headers when the response starts because error handling clears earlier ones.
    public static WebApplication UseSecurityHeaders(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
        }

        app.Use((context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers.XContentTypeOptions = "nosniff";
                headers.XFrameOptions = "DENY";
                headers["Referrer-Policy"] = "no-referrer";

                // These serve pages with scripts of their own.
                if (!context.Request.Path.StartsWithSegments(DashboardPath) && !context.Request.Path.StartsWithSegments(SwaggerPath))
                {
                    headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
                }

                return Task.CompletedTask;
            });

            return next(context);
        });

        return app;
    }

    // Each replica counts for itself.
    private static RateLimitPartition<string> PartitionFor(HttpContext context)
    {
        // A connection is one long request, and the transport polls.
        if (context.Request.Path.StartsWithSegments(HubPath))
        {
            return RateLimitPartition.GetNoLimiter("hub");
        }

        var key = context.User.GetUserName() is { } user ? $"user:{user}" : $"address:{context.Connection.RemoteIpAddress}";
        var options = context.RequestServices.GetRequiredService<IOptions<OperationsOptions>>().Value;

        return RateLimitPartition.GetTokenBucketLimiter(key, _ => new TokenBucketRateLimiterOptions
        {
            TokenLimit = options.RateLimitBurst,
            TokensPerPeriod = options.RateLimitPerSecond,
            ReplenishmentPeriod = TimeSpan.FromSeconds(1)
        });
    }
}
