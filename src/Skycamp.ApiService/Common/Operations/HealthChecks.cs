using Azure.Messaging.ServiceBus;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Skycamp.ApiService.Common.Caching;
using Skycamp.ApiService.Data;

namespace Skycamp.ApiService.Common.Operations;

public sealed class SqlHealthCheck(ApplicationDbContext dbContext) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        await dbContext.Database.OpenConnectionAsync(cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("SELECT 1", cancellationToken);

        return HealthCheckResult.Healthy();
    }
}

public sealed class RedisHealthCheck(RedisGate redis) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var (isAvailable, _) = await redis.TryAsync(db => db.PingAsync(), cancellationToken);

        return new HealthCheckResult(isAvailable ? HealthStatus.Healthy : context.Registration.FailureStatus);
    }
}

public sealed class ServiceBusHealthCheck(ServiceBusSender sender) : IHealthCheck
{
    // Asking for a batch opens the link to the topic and sends nothing.
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        using var batch = await sender.CreateMessageBatchAsync(cancellationToken);

        return HealthCheckResult.Healthy();
    }
}

public sealed class ShutdownHealthCheck(IHostApplicationLifetime lifetime) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
        Task.FromResult(lifetime.ApplicationStopping.IsCancellationRequested ? HealthCheckResult.Unhealthy() : HealthCheckResult.Healthy());
}
