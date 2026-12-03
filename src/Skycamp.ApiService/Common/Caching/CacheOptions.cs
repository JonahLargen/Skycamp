using System.ComponentModel.DataAnnotations;

namespace Skycamp.ApiService.Common.Caching;

public sealed class CacheOptions
{
    public const string SectionName = "Cache";

    // Longest time a request waits for a single Redis operation.
    [Range(typeof(TimeSpan), "00:00:00.010", "00:00:10")]
    public TimeSpan RedisTimeout { get; set; } = TimeSpan.FromMilliseconds(250);

    [Range(typeof(TimeSpan), "00:00:00.500", "00:05:00")]
    public TimeSpan RedisBreakDuration { get; set; } = TimeSpan.FromSeconds(5);

    // Longest time a request waits for another node to load the entry before loading it itself.
    [Range(typeof(TimeSpan), "00:00:00", "00:00:30")]
    public TimeSpan LoadWait { get; set; } = TimeSpan.FromSeconds(2);

    // Frees the entry when the node that loads it dies.
    [Range(typeof(TimeSpan), "00:00:01", "00:01:00")]
    public TimeSpan LoadLease { get; set; } = TimeSpan.FromSeconds(10);
}
