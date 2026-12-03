using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Skycamp.ApiService.Messaging;

// A lagging outbox delays the feed and nothing else, so it degrades the instance without taking it out of rotation.
public sealed class OutboxHealthCheck(OutboxStore store, IOptions<OutboxOptions> options, TimeProvider timeProvider) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var backlog = await store.GetBacklogAsync(cancellationToken);
        var age = backlog.GetAge(timeProvider);

        var data = new Dictionary<string, object>
        {
            ["depth"] = backlog.Depth,
            ["oldestAgeSeconds"] = age.TotalSeconds,
            ["deadLettered"] = backlog.DeadLettered
        };

        return age > options.Value.LagThreshold
            ? HealthCheckResult.Degraded($"The oldest unpublished message is {age} old.", data: data)
            : HealthCheckResult.Healthy(data: data);
    }
}
