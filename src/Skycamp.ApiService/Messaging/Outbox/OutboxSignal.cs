using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Skycamp.ApiService.Data.Messaging;
using System.Data.Common;
using System.Threading.Channels;

namespace Skycamp.ApiService.Messaging;

public sealed class OutboxSignal
{
    private readonly Channel<bool> _channel = Channel.CreateBounded<bool>(new BoundedChannelOptions(1)
    {
        FullMode = BoundedChannelFullMode.DropWrite
    });

    public bool IsPending => _channel.Reader.Count > 0;

    public void Notify() => _channel.Writer.TryWrite(true);

    public ValueTask<bool> WaitAsync(CancellationToken cancellationToken) => _channel.Reader.ReadAsync(cancellationToken);
}

// Inside an explicit transaction the signal waits for the commit, because the publisher cannot see the row before it.
public sealed class OutboxSignalInterceptor(OutboxSignal signal) : SaveChangesInterceptor, IDbTransactionInterceptor
{
    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        NotifyUnlessInTransaction(eventData.Context);

        return result;
    }

    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        NotifyUnlessInTransaction(eventData.Context);

        return ValueTask.FromResult(result);
    }

    public void TransactionCommitted(DbTransaction transaction, TransactionEndEventData eventData)
    {
        NotifyIfStored(eventData.Context);
    }

    public Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        NotifyIfStored(eventData.Context);

        return Task.CompletedTask;
    }

    private void NotifyUnlessInTransaction(DbContext? dbContext)
    {
        if (dbContext?.Database.CurrentTransaction is null)
        {
            NotifyIfStored(dbContext);
        }
    }

    private void NotifyIfStored(DbContext? dbContext)
    {
        if (dbContext?.ChangeTracker.Entries<OutboxMessage>().Any() == true)
        {
            signal.Notify();
        }
    }
}
