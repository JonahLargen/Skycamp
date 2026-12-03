using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Notifications;

namespace Skycamp.ApiService.Jobs;

public sealed partial class NotificationCleanupJob(
    ApplicationDbContext dbContext,
    IOptions<NotificationOptions> options,
    TimeProvider timeProvider,
    ILogger<NotificationCleanupJob> logger)
{
    // Small enough to stay below the lock escalation threshold of 5000.
    private const int DeleteBatchSize = 1000;

    [AutomaticRetry(Attempts = 0)]
    [DisableConcurrentExecution(60)]
    public async Task DeleteExpiredNotificationsAsync(CancellationToken cancellationToken)
    {
        var cutoff = timeProvider.GetUtcNow().UtcDateTime - options.Value.Retention;
        var total = 0;
        int deleted;

        do
        {
            deleted = await dbContext.Notifications
                .Where(n => n.CreatedUtc < cutoff)
                .OrderBy(n => n.CreatedUtc)
                .Take(DeleteBatchSize)
                .ExecuteDeleteAsync(cancellationToken);
            total += deleted;
        }
        while (deleted == DeleteBatchSize);

        LogDeleted(total);
    }

    [LoggerMessage(LogLevel.Information, "Deleted {Count} notifications past retention")]
    private partial void LogDeleted(int count);
}
