using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Data.Common;

namespace Skycamp.ApiService.Data;

// SaveChanges covers tracked entities. Non-query commands cover ExecuteUpdate, ExecuteDelete and raw SQL.
public sealed class ReadOnlyInterceptor : SaveChangesInterceptor, IDbCommandInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ThrowIfReadOnly(eventData.Context);

        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        ThrowIfReadOnly(eventData.Context);

        return ValueTask.FromResult(result);
    }

    public InterceptionResult<int> NonQueryExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
    {
        ThrowIfReadOnly(eventData.Context);

        return result;
    }

    public ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        ThrowIfReadOnly(eventData.Context);

        return ValueTask.FromResult(result);
    }

    private static void ThrowIfReadOnly(DbContext? context)
    {
        if (context is ApplicationDbContext { IsReadOnly: true })
        {
            throw new InvalidOperationException("A query attempted to write to the database.");
        }
    }
}
