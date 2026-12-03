using Skycamp.ApiService.Common.Caching;
using Skycamp.ApiService.Data;
using StackExchange.Redis;

namespace Skycamp.ApiService.Configuration;

public static class CachingExtensions
{
    public static IHostApplicationBuilder AddCaching(this IHostApplicationBuilder builder)
    {
        builder.Services.AddOptions<CacheOptions>()
            .BindConfiguration(CacheOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var backstop = (int)(builder.Configuration.GetSection(CacheOptions.SectionName).Get<CacheOptions>() ?? new CacheOptions()).RedisTimeout.TotalMilliseconds * 4;

        // The API works without Redis, so an outage must not take it out of rotation.
        builder.AddRedisDistributedCache(
            "cache",
            settings => settings.DisableHealthChecks = true,
            redis =>
            {
                redis.AbortOnConnectFail = false;
                // Applies to the calls that HybridCache makes. RedisGate cuts its own off earlier.
                redis.SyncTimeout = backstop;
                redis.AsyncTimeout = backstop;
                redis.BacklogPolicy = BacklogPolicy.FailFast;
            });

        builder.Services.AddHybridCache();
        builder.Services.AddSingleton<CacheMetrics>();
        builder.Services.AddOpenTelemetry().WithMetrics(metrics => metrics.AddMeter(CacheMetrics.MeterName));
        builder.Services.AddSingleton<RedisGate>();
        builder.Services.AddSingleton<CacheGenerations>();
        builder.Services.AddSingleton<QueryCache>();
        builder.Services.AddHostedService<CacheInvalidationRetrier>();

        builder.Services.AddSingleton<CacheInvalidationInterceptor>();
        builder.Services.ConfigureDbContext<ApplicationDbContext>((provider, options) =>
            options.AddInterceptors(provider.GetRequiredService<CacheInvalidationInterceptor>()));

        var loaders =
            from type in typeof(Program).Assembly.GetTypes()
            where type is { IsClass: true, IsAbstract: false }
            from contract in type.GetInterfaces()
            where contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(ICachedQueryLoader<,>)
            select (contract, type);

        foreach (var (contract, type) in loaders)
        {
            builder.Services.AddScoped(contract, type);
        }

        return builder;
    }
}
