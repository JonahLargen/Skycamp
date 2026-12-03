using Azure.Messaging.ServiceBus;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using Skycamp.ApiService.Data.Messaging;
using System.Runtime.Serialization;

namespace Skycamp.ApiService.Messaging;

// Delivery is at least once. A publisher that stops between the send and the update leaves the rows leased, and they
// are sent again once the lease expires. The MessageId stays the same, so the topic drops a repeat inside its duplicate
// detection window and consumers drop later ones.
//
// Rows of one partition are sent in insert order. A row that fails holds back the rest of its partition until it is
// sent or dead lettered. Other partitions continue. Two transactions that write to the same partition at the same time
// have no defined order, because Sequence is assigned on insert and the rows become visible on commit.
public sealed partial class OutboxPublisher(
    OutboxStore store,
    ServiceBusSender sender,
    IOptions<OutboxOptions> options,
    MessagingMetrics metrics,
    TimeProvider timeProvider,
    ILogger<OutboxPublisher> logger)
{
    // Leaves time to record the result before another publisher may take the rows.
    private static readonly TimeSpan _leaseMargin = TimeSpan.FromSeconds(5);

    public async Task<int> PublishPendingAsync(CancellationToken cancellationToken)
    {
        var published = 0;

        for (var i = 0; i < options.Value.MaxBatchesPerRun; i++)
        {
            using var deadline = new CancellationTokenSource(options.Value.LeaseDuration - _leaseMargin, timeProvider);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);

            var lease = await store.ClaimAsync(cancellationToken);

            if (lease.Messages.Count == 0)
            {
                break;
            }

            var (count, canContinue) = await PublishLeaseAsync(lease, linked.Token);

            published += count;

            if (!canContinue)
            {
                break;
            }
        }

        return published;
    }

    private async Task<(int Published, bool CanContinue)> PublishLeaseAsync(OutboxLease lease, CancellationToken cancellationToken)
    {
        var unsettled = lease.Messages.ToDictionary(m => m.Id);
        var queue = new Queue<OutboxMessage>(lease.Messages);
        var blockedPartitions = new HashSet<string>(StringComparer.Ordinal);
        var published = 0;
        var canContinue = true;

        try
        {
            while (queue.Count > 0)
            {
                using var batch = await sender.CreateMessageBatchAsync(cancellationToken);
                var rows = await FillBatchAsync(lease, batch, queue, blockedPartitions, unsettled);

                if (rows.Count == 0)
                {
                    continue;
                }

                try
                {
                    await sender.SendMessagesAsync(batch, cancellationToken);
                }
                catch (Exception exception) when (IsMessageFault(exception))
                {
                    // The broker rejects a batch as a whole, so the messages go out one by one to find the bad one.
                    published += await SendIndividuallyAsync(lease, rows, blockedPartitions, unsettled, cancellationToken);
                    continue;
                }

                await MarkPublishedAsync(lease, rows, unsettled);
                published += rows.Count;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            canContinue = false;
        }
        catch (Exception exception) when (exception is not (SqlException or RetryLimitExceededException))
        {
            // The broker is unreachable or misconfigured. That never dead letters a message, however long it lasts.
            LogBrokerUnavailable(exception, unsettled.Count);
            metrics.Failed(unsettled.Count, "broker");
            canContinue = false;

            await store.DeferAsync(lease.Id, unsettled.Values, isRejected: false, exception.ToString(), CancellationToken.None);
            unsettled.Clear();
        }

        if (unsettled.Count > 0)
        {
            await store.ReleaseAsync(lease.Id, unsettled.Keys, CancellationToken.None);
        }

        return (published, canContinue);
    }

    private async Task<List<OutboxMessage>> FillBatchAsync(
        OutboxLease lease,
        ServiceBusMessageBatch batch,
        Queue<OutboxMessage> queue,
        HashSet<string> blockedPartitions,
        Dictionary<Guid, OutboxMessage> unsettled)
    {
        var rows = new List<OutboxMessage>();

        while (queue.TryPeek(out var row))
        {
            if (!blockedPartitions.Contains(row.PartitionKey))
            {
                if (batch.TryAddMessage(CreateMessage(row)))
                {
                    rows.Add(row);
                }
                else if (rows.Count > 0)
                {
                    break;
                }
                else
                {
                    await DeadLetterAsync(lease, row, "The message exceeds the maximum size of a batch.", unsettled);
                }
            }

            queue.Dequeue();
        }

        return rows;
    }

    private async Task<int> SendIndividuallyAsync(
        OutboxLease lease,
        List<OutboxMessage> rows,
        HashSet<string> blockedPartitions,
        Dictionary<Guid, OutboxMessage> unsettled,
        CancellationToken cancellationToken)
    {
        var published = 0;

        foreach (var row in rows.Where(r => !blockedPartitions.Contains(r.PartitionKey)))
        {
            try
            {
                await sender.SendMessageAsync(CreateMessage(row), cancellationToken);
            }
            catch (Exception exception) when (IsMessageFault(exception))
            {
                metrics.Failed(1, "message");

                if (row.Rejections + 1 >= options.Value.MaxAttempts)
                {
                    await DeadLetterAsync(lease, row, exception.ToString(), unsettled);
                }
                else
                {
                    LogPublishFailed(exception, row.Id, row.Type, row.Attempts + 1);
                    blockedPartitions.Add(row.PartitionKey);
                    await store.DeferAsync(lease.Id, [row], isRejected: true, exception.ToString(), CancellationToken.None);
                    unsettled.Remove(row.Id);
                }

                continue;
            }

            await MarkPublishedAsync(lease, [row], unsettled);
            published++;
        }

        return published;
    }

    private async Task MarkPublishedAsync(OutboxLease lease, List<OutboxMessage> rows, Dictionary<Guid, OutboxMessage> unsettled)
    {
        // Not cancellable. The messages are out, and stopping here would publish them a second time.
        await store.MarkPublishedAsync(lease.Id, [.. rows.Select(r => r.Id)], CancellationToken.None);
        metrics.Published(rows.Count);

        foreach (var row in rows)
        {
            unsettled.Remove(row.Id);
        }
    }

    private async Task DeadLetterAsync(OutboxLease lease, OutboxMessage row, string error, Dictionary<Guid, OutboxMessage> unsettled)
    {
        LogDeadLettered(row.Id, row.Type, error);
        await store.DeadLetterAsync(lease.Id, row, error, CancellationToken.None);
        metrics.DeadLettered(row.Type);
        unsettled.Remove(row.Id);
    }

    private static ServiceBusMessage CreateMessage(OutboxMessage row)
    {
        var message = new ServiceBusMessage(row.Payload)
        {
            MessageId = row.Id.ToString("D"),
            SessionId = row.PartitionKey,
            Subject = row.Type,
            ContentType = "application/json"
        };

        MessageTracing.Inject(row, message);

        return message;
    }

    // Anything not listed here counts as a broker problem, which is retried without limit.
    private static bool IsMessageFault(Exception exception) => exception switch
    {
        ServiceBusException { IsTransient: false, Reason: ServiceBusFailureReason.MessageSizeExceeded or ServiceBusFailureReason.GeneralError } => true,
        ArgumentException or SerializationException => true,
        _ => false
    };

    [LoggerMessage(LogLevel.Error, "Broker unavailable, deferring {Count} outbox messages")]
    private partial void LogBrokerUnavailable(Exception exception, int count);

    [LoggerMessage(LogLevel.Warning, "Failed to publish outbox message {MessageId} of type {MessageType}, attempt {Attempt}")]
    private partial void LogPublishFailed(Exception exception, Guid messageId, string messageType, int attempt);

    [LoggerMessage(LogLevel.Error, "Dead lettered outbox message {MessageId} of type {MessageType}: {Error}")]
    private partial void LogDeadLettered(Guid messageId, string messageType, string error);
}
