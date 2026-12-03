using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Skycamp.ApiService.Data;
using System.Collections.Concurrent;
using System.Data.Common;

namespace Skycamp.ApiService.IntegrationTests.Infrastructure;

// Records the state of the context behind every statement the API reads with.
public sealed class CommandRecorder : DbCommandInterceptor
{
    private readonly ConcurrentQueue<RecordedCommand> _commands = new();

    private readonly ConcurrentQueue<string> _statements = new();

    public IReadOnlyCollection<string> Statements => _statements;

    public IReadOnlyCollection<RecordedCommand> Commands => _commands;

    public void Reset()
    {
        _commands.Clear();
        _statements.Clear();
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is ApplicationDbContext context)
        {
            _statements.Enqueue(command.CommandText);
            _commands.Enqueue(new RecordedCommand(
                context.IsReadOnly,
                context.ChangeTracker.QueryTrackingBehavior == QueryTrackingBehavior.NoTracking,
                command.Transaction is not null));
        }

        return ValueTask.FromResult(result);
    }
}

public sealed record RecordedCommand(bool IsReadOnly, bool IsNoTracking, bool IsInTransaction);
