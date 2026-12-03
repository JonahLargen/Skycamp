using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Skycamp.ApiService.Common.Caching;

public sealed class CacheMetrics
{
    public const string MeterName = "Skycamp.ApiService.Caching";

    private readonly Counter<long> _requests;
    private readonly Counter<long> _leaseWaits;
    private readonly Counter<long> _invalidations;
    private readonly Histogram<double> _loadDuration;

    public CacheMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(MeterName);

        _requests = meter.CreateCounter<long>("skycamp.cache.requests", "{request}", "Cached queries by outcome: hit, miss or bypass.");
        _leaseWaits = meter.CreateCounter<long>("skycamp.cache.lease_waits", "{wait}", "Loads that had to wait for another node.");
        _invalidations = meter.CreateCounter<long>("skycamp.cache.invalidations", "{tag}", "Tags sent to Redis for invalidation, by outcome.");
        _loadDuration = meter.CreateHistogram<double>("skycamp.cache.load.duration", "s", "Time to load a payload from the database.");
    }

    public void Requested(string query, string outcome) => _requests.Add(1, new TagList { { "query", query }, { "outcome", outcome } });

    public void WaitedForLease(string query) => _leaseWaits.Add(1, new KeyValuePair<string, object?>("query", query));

    public void Invalidated(int count, bool isConfirmed) =>
        _invalidations.Add(count, new KeyValuePair<string, object?>("outcome", isConfirmed ? "confirmed" : "deferred"));

    // Tells a slow loader ("wait_elapsed") from a slow or missing Redis ("redis_unavailable").
    public void Loaded(string query, string reason, TimeSpan elapsed) =>
        _loadDuration.Record(elapsed.TotalSeconds, new TagList { { "query", query }, { "reason", reason } });
}
