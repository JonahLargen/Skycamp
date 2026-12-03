using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Messaging;

namespace Skycamp.ApiService.Messaging;

public sealed record OutboxLease(Guid Id, IReadOnlyList<OutboxMessage> Messages);

// Claims and settles outbox rows. Both run under one application lock, held for the length of a short statement and
// never while talking to the broker. Without it two claims could each take part of the same partition.
public sealed class OutboxStore(ApplicationDbContext dbContext, IOptions<OutboxOptions> options, TimeProvider timeProvider)
{
    private DateTime UtcNow => timeProvider.GetUtcNow().UtcDateTime;

    // A row is claimable when no earlier pending row of its partition, the row itself included, is leased or waiting
    // for a retry. READPAST skips rows of uncommitted inserts, so a claim never waits for a slow request.
    public async Task<OutboxLease> ClaimAsync(CancellationToken cancellationToken)
    {
        var leaseId = Guid.NewGuid();
        var now = UtcNow;
        var lockedUntil = now + options.Value.LeaseDuration;
        var batchSize = options.Value.BatchSize;

        var claimed = await ExecuteLockedAsync(ct => dbContext.Database.ExecuteSqlAsync(
            $"""
            WITH candidates AS
            (
                SELECT TOP ({batchSize}) m.[LockId], m.[LockedUntilUtc]
                FROM [messaging].[OutboxMessages] AS m WITH (UPDLOCK, READPAST, ROWLOCK)
                WHERE m.[ProcessedOnUtc] IS NULL
                    AND m.[DeadLetteredOnUtc] IS NULL
                    AND NOT EXISTS
                    (
                        SELECT 1
                        FROM [messaging].[OutboxMessages] AS b WITH (READPAST)
                        WHERE b.[ProcessedOnUtc] IS NULL
                            AND b.[DeadLetteredOnUtc] IS NULL
                            AND b.[PartitionKey] = m.[PartitionKey]
                            AND b.[Sequence] <= m.[Sequence]
                            AND (b.[NextAttemptOnUtc] > {now} OR b.[LockedUntilUtc] > {now})
                    )
                ORDER BY m.[Sequence]
            )
            UPDATE candidates
            SET [LockId] = {leaseId}, [LockedUntilUtc] = {lockedUntil};
            """, ct), cancellationToken);

        if (claimed == 0)
        {
            return new OutboxLease(leaseId, []);
        }

        var messages = await dbContext.OutboxMessages
            .AsNoTracking()
            .Where(m => m.ProcessedOnUtc == null && m.DeadLetteredOnUtc == null && m.LockId == leaseId)
            .OrderBy(m => m.Sequence)
            .ToListAsync(cancellationToken);

        return new OutboxLease(leaseId, messages);
    }

    public Task<int> MarkPublishedAsync(Guid leaseId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        var now = UtcNow;

        // The lease is not checked here. The broker has the message, so sending it again would only add a duplicate.
        return ExecuteLockedAsync(ct => dbContext.OutboxMessages
            .Where(m => ids.Contains(m.Id) && m.ProcessedOnUtc == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(m => m.ProcessedOnUtc, now)
                .SetProperty(m => m.Attempts, m => m.LockId == leaseId ? m.Attempts + 1 : m.Attempts)
                .SetProperty(m => m.LastError, (string?)null)
                .SetProperty(m => m.NextAttemptOnUtc, (DateTime?)null)
                .SetProperty(m => m.LockId, (Guid?)null)
                .SetProperty(m => m.LockedUntilUtc, (DateTime?)null), ct), cancellationToken);
    }

    public Task<int> DeferAsync(
        Guid leaseId, IReadOnlyCollection<OutboxMessage> messages, bool isRejected, string error, CancellationToken cancellationToken)
    {
        var now = UtcNow;

        return ExecuteLockedAsync(async ct =>
        {
            var deferred = 0;

            foreach (var group in messages.GroupBy(m => m.Attempts + 1, m => m.Id))
            {
                var nextAttempt = now + options.Value.GetRetryDelay(group.Key);

                deferred += await Owned(leaseId, [.. group])
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(m => m.Attempts, group.Key)
                        .SetProperty(m => m.Rejections, m => isRejected ? m.Rejections + 1 : m.Rejections)
                        .SetProperty(m => m.LastError, Truncate(error))
                        .SetProperty(m => m.NextAttemptOnUtc, nextAttempt)
                        .SetProperty(m => m.LockId, (Guid?)null)
                        .SetProperty(m => m.LockedUntilUtc, (DateTime?)null), ct);
            }

            return deferred;
        }, cancellationToken);
    }

    public Task<int> DeadLetterAsync(Guid leaseId, OutboxMessage message, string error, CancellationToken cancellationToken)
    {
        var now = UtcNow;

        return ExecuteLockedAsync(ct => Owned(leaseId, [message.Id])
            .ExecuteUpdateAsync(s => s
                .SetProperty(m => m.DeadLetteredOnUtc, now)
                .SetProperty(m => m.Attempts, message.Attempts + 1)
                .SetProperty(m => m.LastError, Truncate(error))
                .SetProperty(m => m.NextAttemptOnUtc, (DateTime?)null)
                .SetProperty(m => m.LockId, (Guid?)null)
                .SetProperty(m => m.LockedUntilUtc, (DateTime?)null), ct), cancellationToken);
    }

    public Task<int> ReleaseAsync(Guid leaseId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        return ExecuteLockedAsync(ct => Owned(leaseId, ids)
            .ExecuteUpdateAsync(s => s
                .SetProperty(m => m.LockId, (Guid?)null)
                .SetProperty(m => m.LockedUntilUtc, (DateTime?)null), ct), cancellationToken);
    }

    public async Task<OutboxBacklog> GetBacklogAsync(CancellationToken cancellationToken)
    {
        var pending = dbContext.OutboxMessages.Where(m => m.ProcessedOnUtc == null && m.DeadLetteredOnUtc == null);

        var depth = await pending.CountAsync(cancellationToken);
        var oldest = await pending.MinAsync(m => (DateTime?)m.OccurredOnUtc, cancellationToken);
        var deadLettered = await dbContext.OutboxMessages.CountAsync(m => m.DeadLetteredOnUtc != null, cancellationToken);

        return new OutboxBacklog(depth, oldest, deadLettered);
    }

    private IQueryable<OutboxMessage> Owned(Guid leaseId, IReadOnlyCollection<Guid> ids)
    {
        return dbContext.OutboxMessages.Where(m => ids.Contains(m.Id) && m.LockId == leaseId);
    }

    private Task<int> ExecuteLockedAsync(Func<CancellationToken, Task<int>> operation, CancellationToken cancellationToken)
    {
        return dbContext.Database.CreateExecutionStrategy().ExecuteAsync(async ct =>
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);

            await dbContext.Database.ExecuteSqlAsync(
                $"""
                DECLARE @result int;
                EXEC @result = sp_getapplock @Resource = N'skycamp-outbox', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
                IF @result < 0 THROW 50000, N'The outbox lock was not granted.', 1;
                """, ct);

            var affected = await operation(ct);

            await transaction.CommitAsync(ct);

            return affected;
        }, cancellationToken);
    }

    private static string Truncate(string error)
    {
        return error.Length <= OutboxMessage.MaxErrorLength ? error : error[..OutboxMessage.MaxErrorLength];
    }
}
