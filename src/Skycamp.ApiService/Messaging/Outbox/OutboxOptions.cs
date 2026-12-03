using System.ComponentModel.DataAnnotations;

namespace Skycamp.ApiService.Messaging;

public sealed class OutboxOptions
{
    public const string SectionName = "Outbox";

    [Range(1, 1000)]
    public int BatchSize { get; set; } = 100;

    // Caps one run so that a large backlog does not hold a Hangfire worker indefinitely.
    [Range(1, 1000)]
    public int MaxBatchesPerRun { get; set; } = 20;

    // A row claimed by a publisher that died becomes available again after this time.
    [Range(typeof(TimeSpan), "00:00:15", "00:30:00")]
    public TimeSpan LeaseDuration { get; set; } = TimeSpan.FromMinutes(1);

    [Range(1, 100)]
    public int MaxAttempts { get; set; } = 8;

    [Range(typeof(TimeSpan), "00:00:00.1", "00:05:00")]
    public TimeSpan BaseRetryDelay { get; set; } = TimeSpan.FromSeconds(2);

    [Range(typeof(TimeSpan), "00:00:01", "01:00:00")]
    public TimeSpan MaxRetryDelay { get; set; } = TimeSpan.FromMinutes(2);

    [Range(typeof(TimeSpan), "01:00:00", "365.00:00:00")]
    public TimeSpan ProcessedRetention { get; set; } = TimeSpan.FromDays(7);

    // Has to outlive any redelivery, including a replay from a dead letter queue.
    [Range(typeof(TimeSpan), "1.00:00:00", "365.00:00:00")]
    public TimeSpan InboxRetention { get; set; } = TimeSpan.FromDays(30);

    [Range(typeof(TimeSpan), "00:00:01", "01:00:00")]
    public TimeSpan LagThreshold { get; set; } = TimeSpan.FromMinutes(1);

    [Range(typeof(TimeSpan), "00:00:01", "00:10:00")]
    public TimeSpan MonitorInterval { get; set; } = TimeSpan.FromSeconds(15);

    public TimeSpan GetRetryDelay(int attempts)
    {
        var exponential = BaseRetryDelay * Math.Pow(2, Math.Clamp(attempts - 1, 0, 20));

        return exponential < MaxRetryDelay ? exponential : MaxRetryDelay;
    }
}
