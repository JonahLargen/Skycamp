using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Skycamp.ApiService.IntegrationTests.Infrastructure;

// Runs a statement on a separate connection between a handler's reads and its save, which stands in for a
// competing request without depending on timing.
public sealed class SaveInterference(string connectionString) : SaveChangesInterceptor
{
    private string? _pendingSql;
    private Func<Task>? _pendingAction;
    private Exception? _pendingFailure;

    public bool IsPending => _pendingSql is not null;

    public void BeforeNextSave(string sql) => _pendingSql = sql;

    public void BeforeNextSave(Func<Task> action) => _pendingAction = action;

    public void FailNextSave(Exception exception) => _pendingFailure = exception;

    public void Reset()
    {
        _pendingSql = null;
        _pendingAction = null;
        _pendingFailure = null;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref _pendingFailure, null) is { } failure)
        {
            throw failure;
        }

        if (Interlocked.Exchange(ref _pendingAction, null) is { } action)
        {
            await action();
        }

        if (Interlocked.Exchange(ref _pendingSql, null) is { } sql)
        {
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var command = new SqlCommand(sql, connection);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        return result;
    }
}
