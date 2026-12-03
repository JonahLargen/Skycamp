using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Data.Common;
using System.Runtime.CompilerServices;

namespace Skycamp.ApiService.Common.Caching;

// Collects tags while saving and invalidates them once the transaction has ended. Doing it earlier would let a reader
// cache the old state again under the new generation.
public sealed class CacheInvalidationInterceptor(CacheGenerations generations) : SaveChangesInterceptor, IDbTransactionInterceptor
{
    private readonly ConditionalWeakTable<DbContext, HashSet<string>> _changes = [];

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Collect(eventData.Context);

        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Collect(eventData.Context);

        return ValueTask.FromResult(result);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        if (eventData.Context?.Database.CurrentTransaction is null)
        {
            Invalidate(eventData.Context);
        }

        return result;
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context?.Database.CurrentTransaction is null)
        {
            await InvalidateAsync(eventData.Context);
        }

        return result;
    }

    public void TransactionCommitted(DbTransaction transaction, TransactionEndEventData eventData) => Invalidate(eventData.Context);

    public Task TransactionCommittedAsync(
        DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default) =>
        InvalidateAsync(eventData.Context);

    // A commit that reports a failure may still have reached the server.
    public void TransactionFailed(DbTransaction transaction, TransactionErrorEventData eventData) => Invalidate(eventData.Context);

    public Task TransactionFailedAsync(
        DbTransaction transaction, TransactionErrorEventData eventData, CancellationToken cancellationToken = default) =>
        InvalidateAsync(eventData.Context);

    public void TransactionRolledBack(DbTransaction transaction, TransactionEndEventData eventData) => Take(eventData.Context);

    public Task TransactionRolledBackAsync(
        DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        Take(eventData.Context);

        return Task.CompletedTask;
    }

    private void Collect(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var tags = context.ChangeTracker.Entries().Select(CacheTags.AffectedBy).OfType<string>().ToList();

        if (tags.Count > 0)
        {
            _changes.GetOrCreateValue(context).UnionWith(tags);
        }
    }

    private HashSet<string> Take(DbContext? context)
    {
        if (context is null || !_changes.TryGetValue(context, out var tags))
        {
            return [];
        }

        _changes.Remove(context);

        return tags;
    }

    private void Invalidate(DbContext? context) => InvalidateAsync(context).GetAwaiter().GetResult();

    // The request may be gone by now, but the change is committed and the invalidation still has to happen.
    private async Task InvalidateAsync(DbContext? context)
    {
        var tags = Take(context);

        if (tags.Count > 0)
        {
            await generations.InvalidateAsync(tags, CancellationToken.None);
        }
    }
}
