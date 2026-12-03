using StackExchange.Redis;
using System.Collections.Concurrent;

namespace Skycamp.ApiService.Common.Caching;

// Every tag has a random token in Redis which is part of the keys that depend on it. Replacing the token makes those
// entries unreachable on every node, including entries that a slow reader stores afterwards under the token it started
// with. Tokens are random so that one that was evicted is never handed out again.
public sealed partial class CacheGenerations(RedisGate redis, CacheMetrics metrics, ILogger<CacheGenerations> logger)
{
    // Longer than any entry lives. A token that expired earlier would only cause a miss.
    private static readonly TimeSpan _tokenLifetime = TimeSpan.FromDays(1);

    private readonly ConcurrentDictionary<string, long> _pending = [];
    private long _pendingSequence;

    // Increases with every change made by this node.
    public long LocalChanges => Interlocked.Read(ref _pendingSequence);

    // Returns null when the tokens cannot be trusted and the cache must not be used.
    public async Task<string?> TryResolveAsync(IReadOnlyList<string> tags, CancellationToken ct)
    {
        if (tags.Any(_pending.ContainsKey) && !await FlushAsync(ct))
        {
            return null;
        }

        var (isAvailable, tokens) = await redis.TryAsync(db => ResolveAsync(db, tags), ct);

        return isAvailable ? tokens : null;
    }

    public async Task InvalidateAsync(IReadOnlyCollection<string> tags, CancellationToken ct)
    {
        // Registered first, so that reads on this node leave the cache alone until Redis has confirmed.
        foreach (var tag in tags)
        {
            _pending[tag] = Interlocked.Increment(ref _pendingSequence);
        }

        if (!await FlushAsync(ct))
        {
            LogDeferred(tags.Count);
        }
    }

    public async Task<bool> FlushAsync(CancellationToken ct)
    {
        var batch = _pending.ToArray();

        if (batch.Length == 0)
        {
            return true;
        }

        var (isAvailable, _) = await redis.TryAsync(
            async db =>
            {
                await Task.WhenAll(batch.Select(p => db.StringSetAsync(KeyFor(p.Key), NewToken(), _tokenLifetime)));
                return true;
            },
            ct);

        metrics.Invalidated(batch.Length, isAvailable);

        if (isAvailable)
        {
            foreach (var pending in batch)
            {
                // Keeps a tag that was invalidated again in the meantime.
                _pending.TryRemove(pending);
            }
        }

        return isAvailable;
    }

    private static async Task<string> ResolveAsync(IDatabase db, IReadOnlyList<string> tags)
    {
        RedisKey[] keys = [.. tags.Select(KeyFor)];
        var tokens = await db.StringGetAsync(keys);

        for (var i = 0; i < keys.Length; i++)
        {
            if (tokens[i].IsNull)
            {
                await db.StringSetAsync(keys[i], NewToken(), _tokenLifetime, When.NotExists);
                tokens[i] = await db.StringGetAsync(keys[i]);
            }
        }

        // A token evicted between the two commands is replaced by a unique one, whose entry is never found again.
        return string.Join('.', tokens.Select(t => t.IsNull ? NewToken() : t));
    }

    private static RedisKey KeyFor(string tag) => $"skycamp:generation:{tag}";

    private static RedisValue NewToken() => Guid.NewGuid().ToString("N");

    [LoggerMessage(LogLevel.Warning, "Redis did not confirm the invalidation of {Count} tags, it will be retried")]
    private partial void LogDeferred(int count);
}
