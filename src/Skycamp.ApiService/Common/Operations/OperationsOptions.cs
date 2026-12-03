using System.ComponentModel.DataAnnotations;

namespace Skycamp.ApiService.Common.Operations;

public sealed class OperationsOptions
{
    public const string SectionName = "Operations";

    [Range(1, int.MaxValue)]
    public int RateLimitBurst { get; set; } = 200;

    [Range(1, int.MaxValue)]
    public int RateLimitPerSecond { get; set; } = 20;

    // The largest valid body, a todo with notes, is well below this.
    [Range(1024, long.MaxValue)]
    public long MaxRequestBodySize { get; set; } = 64 * 1024;

    [Range(typeof(TimeSpan), "00:00:00.100", "00:10:00")]
    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(30);

    // Time for load balancers to notice that the instance is going away before it stops accepting connections.
    [Range(typeof(TimeSpan), "00:00:00", "00:01:00")]
    public TimeSpan ShutdownDelay { get; set; } = TimeSpan.FromSeconds(5);

    [Range(typeof(TimeSpan), "00:00:01", "00:05:00")]
    public TimeSpan ShutdownTimeout { get; set; } = TimeSpan.FromSeconds(30);
}
