using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Messaging;

namespace Skycamp.ApiService.Jobs;

// Dead lettered rows stay until someone resolves them.
public sealed partial class OutboxCleanupJob(
    ApplicationDbContext dbContext,
    IOptions<OutboxOptions> options,
    TimeProvider timeProvider,
    ILogger<OutboxCleanupJob> logger)
{
    // Small enough to stay below the lock escalation threshold of 5000.
    private const int DeleteBatchSize = 2000;

    [AutomaticRetry(Attempts = 0)]
    [DisableConcurrentExecution(60)]
    public async Task DeleteExpiredMessagesAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var outboxCutoff = now - options.Value.ProcessedRetention;
        var inboxCutoff = now - options.Value.InboxRetention;

        var outboxCount = await DeleteInBatchesAsync(dbContext.OutboxMessages
            .Where(m => m.ProcessedOnUtc < outboxCutoff)
            .OrderBy(m => m.ProcessedOnUtc), cancellationToken);

        var inboxCount = await DeleteInBatchesAsync(dbContext.InboxMessages
            .Where(m => m.ProcessedOnUtc < inboxCutoff)
            .OrderBy(m => m.ProcessedOnUtc), cancellationToken);

        LogDeleted(outboxCount, inboxCount);
    }

    private static async Task<int> DeleteInBatchesAsync<T>(IOrderedQueryable<T> query, CancellationToken cancellationToken)
    {
        var total = 0;
        int deleted;

        do
        {
            deleted = await query.Take(DeleteBatchSize).ExecuteDeleteAsync(cancellationToken);
            total += deleted;
        }
        while (deleted == DeleteBatchSize);

        return total;
    }

    [LoggerMessage(LogLevel.Information, "Deleted {OutboxCount} outbox and {InboxCount} inbox messages past retention")]
    private partial void LogDeleted(int outboxCount, int inboxCount);
}
