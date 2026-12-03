using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Skycamp.ApiService.Data;

namespace Skycamp.ApiService.Common.Cqrs;

public sealed class TransactionMiddleware<TCommand, TResult>(ApplicationDbContext dbContext) : ICommandMiddleware<TCommand, TResult>
    where TCommand : FastEndpoints.ICommand<TResult>, IWriteMessage
{
    public Task<TResult> ExecuteAsync(TCommand command, CommandDelegate<TResult> next, CancellationToken ct)
    {
        return dbContext.Database.CreateExecutionStrategy().ExecuteAsync(
            async cancellationToken =>
            {
                // A failed attempt leaves its entities behind.
                dbContext.ChangeTracker.Clear();

                await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

                var result = await next();

                await CommitAsync(transaction, cancellationToken);

                return result;
            },
            ct);
    }

    private static async Task CommitAsync(IDbContextTransaction transaction, CancellationToken ct)
    {
        try
        {
            await transaction.CommitAsync(ct);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The commit may have reached the server, so the execution strategy must not run the command again.
            throw new CommitOutcomeUnknownException(exception);
        }
    }
}

public sealed class CommitOutcomeUnknownException(Exception innerException)
    : Exception("The transaction may or may not have been committed.", innerException);
