using Hangfire;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Data;

namespace Skycamp.ApiService.Jobs;

public sealed partial class IdempotencyCleanupJob(
    ApplicationDbContext dbContext,
    TimeProvider timeProvider,
    ILogger<IdempotencyCleanupJob> logger)
{
    // Small enough to stay below the lock escalation threshold of 5000.
    private const int DeleteBatchSize = 2000;

    [AutomaticRetry(Attempts = 0)]
    [DisableConcurrentExecution(60)]
    public async Task DeleteExpiredRequestsAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var total = 0;
        int deleted;

        do
        {
            deleted = await dbContext.IdempotentRequests
                .Where(r => r.ExpiresUtc <= now)
                .OrderBy(r => r.ExpiresUtc)
                .Take(DeleteBatchSize)
                .ExecuteDeleteAsync(cancellationToken);
            total += deleted;
        }
        while (deleted == DeleteBatchSize);

        LogDeleted(total);
    }

    [LoggerMessage(LogLevel.Information, "Deleted {Count} expired idempotent requests")]
    private partial void LogDeleted(int count);
}
