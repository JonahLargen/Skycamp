using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Data;

namespace Skycamp.ApiService.Common.Cqrs;

public sealed class ReadOnlyMiddleware<TQuery, TResult>(ApplicationDbContext dbContext) : ICommandMiddleware<TQuery, TResult>
    where TQuery : IQuery<TResult>
{
    public async Task<TResult> ExecuteAsync(TQuery command, CommandDelegate<TResult> next, CancellationToken ct)
    {
        var tracking = dbContext.ChangeTracker.QueryTrackingBehavior;

        dbContext.IsReadOnly = true;
        dbContext.ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.NoTracking;

        try
        {
            return await next();
        }
        finally
        {
            dbContext.IsReadOnly = false;
            dbContext.ChangeTracker.QueryTrackingBehavior = tracking;
        }
    }
}
