namespace Skycamp.ApiService.Common.Caching;

// Marks a query whose payload is shared between callers. The handler checks access against SQL on every request and
// reads the payload afterwards, so the key carries no user and a payload must not depend on one.
public interface ICachedQuery<TPayload>
{
    string CacheKey { get; }

    IReadOnlyList<string> CacheTags { get; }

    // Bounds how long an entry can outlive a change when the invalidation never reaches Redis.
    TimeSpan CacheDuration { get; }
}

// Runs in its own scope, because a load can outlive the request that started it when others wait for the same entry.
public interface ICachedQueryLoader<in TQuery, TPayload>
    where TQuery : ICachedQuery<TPayload>
{
    Task<TPayload> LoadAsync(TQuery query, CancellationToken ct);
}
