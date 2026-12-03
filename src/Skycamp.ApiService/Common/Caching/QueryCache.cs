using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Options;
using Skycamp.ApiService.Data;
using StackExchange.Redis;

namespace Skycamp.ApiService.Common.Caching;

// HybridCache shares a load between the requests of one process. The lease in Redis extends that to other nodes.
public sealed class QueryCache(
    HybridCache cache,
    CacheGenerations generations,
    RedisGate redis,
    IServiceScopeFactory scopeFactory,
    IOptions<CacheOptions> options,
    CacheMetrics metrics,
    TimeProvider timeProvider)
{
    private static readonly TimeSpan _pollInterval = TimeSpan.FromMilliseconds(25);

    // Nodes running another build may shape the payload differently during a rollout.
    private static readonly string _build = typeof(QueryCache).Assembly.ManifestModule.ModuleVersionId.ToString("N")[..8];

    private static readonly HybridCacheEntryOptions _peek = new()
    {
        Flags = HybridCacheEntryFlags.DisableUnderlyingData | HybridCacheEntryFlags.DisableLocalCache
    };

    private static readonly HybridCacheEntryOptions _shareOnly = new()
    {
        Flags = HybridCacheEntryFlags.DisableLocalCache | HybridCacheEntryFlags.DisableDistributedCache
    };

    public async Task<TPayload> GetAsync<TQuery, TPayload>(TQuery query, CancellationToken ct)
        where TQuery : ICachedQuery<TPayload>
        where TPayload : class
    {
        var name = typeof(TQuery).Name;
        var generation = await generations.TryResolveAsync(query.CacheTags, ct);

        if (generation is null)
        {
            metrics.Requested(name, "bypass");

            return await LoadWithoutRedisAsync<TQuery, TPayload>(query, ct);
        }

        var key = $"skycamp:{_build}:{name}:{query.CacheKey}:{generation}";
        var duration = WithJitter(query.CacheDuration);
        var isMiss = false;

        var payload = await cache.GetOrCreateAsync(
            key,
            async token =>
            {
                isMiss = true;

                return await LoadOnceAcrossNodesAsync<TQuery, TPayload>(query, key, duration, token);
            },
            new HybridCacheEntryOptions
            {
                Expiration = duration,
                LocalCacheExpiration = duration,
                // The loader writes to Redis itself, before it gives up the lease.
                Flags = HybridCacheEntryFlags.DisableDistributedCacheWrite
            },
            cancellationToken: ct);

        metrics.Requested(name, isMiss ? "miss" : "hit");

        return payload;
    }

    // Stores nothing, and only joins a load that began after the last change made by this node. With Redis gone, a
    // change made by another node can be missed for as long as one load takes.
    private async Task<TPayload> LoadWithoutRedisAsync<TQuery, TPayload>(TQuery query, CancellationToken ct)
        where TQuery : ICachedQuery<TPayload>
        where TPayload : class
    {
        return await cache.GetOrCreateAsync(
            $"skycamp:shared:{typeof(TQuery).Name}:{query.CacheKey}:{generations.LocalChanges}",
            async token => await LoadAsync<TQuery, TPayload>(query, "redis_unavailable", token),
            _shareOnly,
            cancellationToken: ct);
    }

    private async Task<TPayload> LoadOnceAcrossNodesAsync<TQuery, TPayload>(TQuery query, string key, TimeSpan duration, CancellationToken ct)
        where TQuery : ICachedQuery<TPayload>
        where TPayload : class
    {
        var leaseKey = $"{key}:lease";
        RedisValue token = Guid.NewGuid().ToString("N");
        var started = timeProvider.GetTimestamp();
        var hasWaited = false;

        while (true)
        {
            var (isAvailable, isTaken) = await redis.TryAsync(db => db.LockTakeAsync(leaseKey, token, options.Value.LoadLease), ct);

            if (!isAvailable)
            {
                return await LoadAsync<TQuery, TPayload>(query, "redis_unavailable", ct);
            }

            try
            {
                if (await PeekAsync<TPayload>(key, ct) is { } stored)
                {
                    return stored;
                }

                if (isTaken || timeProvider.GetElapsedTime(started) >= options.Value.LoadWait)
                {
                    var payload = await LoadAsync<TQuery, TPayload>(query, isTaken ? "lease_taken" : "wait_elapsed", ct);

                    await cache.SetAsync(
                        key,
                        payload,
                        new HybridCacheEntryOptions { Expiration = duration, Flags = HybridCacheEntryFlags.DisableLocalCache },
                        cancellationToken: ct);

                    return payload;
                }
            }
            finally
            {
                if (isTaken)
                {
                    // Only deletes the lease if it still holds the token.
                    await redis.TryAsync(db => db.LockReleaseAsync(leaseKey, token), CancellationToken.None);
                }
            }

            if (!hasWaited)
            {
                hasWaited = true;
                metrics.WaitedForLease(typeof(TQuery).Name);
            }

            await Task.Delay(_pollInterval, timeProvider, ct);
        }
    }

    private async Task<TPayload?> PeekAsync<TPayload>(string key, CancellationToken ct)
        where TPayload : class
    {
        return await cache.GetOrCreateAsync(key, static _ => ValueTask.FromResult<TPayload?>(null), _peek, cancellationToken: ct);
    }

    private async Task<TPayload> LoadAsync<TQuery, TPayload>(TQuery query, string reason, CancellationToken ct)
        where TQuery : ICachedQuery<TPayload>
    {
        await using var scope = scopeFactory.CreateAsyncScope();

        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        dbContext.IsReadOnly = true;
        dbContext.ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.NoTracking;

        var started = timeProvider.GetTimestamp();
        var payload = await scope.ServiceProvider.GetRequiredService<ICachedQueryLoader<TQuery, TPayload>>().LoadAsync(query, ct);

        metrics.Loaded(typeof(TQuery).Name, reason, timeProvider.GetElapsedTime(started));

        return payload;
    }

    // Keeps entries that were loaded together from expiring together.
    private static TimeSpan WithJitter(TimeSpan duration) => duration * (0.9 + (Random.Shared.NextDouble() * 0.2));
}
