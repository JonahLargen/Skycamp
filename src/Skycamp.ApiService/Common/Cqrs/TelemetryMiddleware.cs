using FastEndpoints;
using FluentValidation;
using Microsoft.Data.SqlClient;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Tracing;
using System.Diagnostics;

namespace Skycamp.ApiService.Common.Cqrs;

public sealed partial class TelemetryMiddleware<TMessage, TResult>(ILogger<TelemetryMiddleware<TMessage, TResult>> logger)
    : ICommandMiddleware<TMessage, TResult>
    where TMessage : FastEndpoints.ICommand<TResult>
{
    private static readonly string _name = typeof(TMessage).Name;
    private static readonly string _kind = typeof(TMessage).IsAssignableTo(typeof(IWriteMessage)) ? "command" : "query";

    public async Task<TResult> ExecuteAsync(TMessage command, CommandDelegate<TResult> next, CancellationToken ct)
    {
        using var activity = TelemetryConstants.ActivitySource.StartActivity(_name);

        activity?.SetTag("skycamp.message.kind", _kind);

        LogPayload(command);

        var started = Stopwatch.GetTimestamp();

        try
        {
            var result = await next();

            Record(started, "handled");
            LogHandled(_kind, _name, Stopwatch.GetElapsedTime(started).TotalMilliseconds);

            return result;
        }
        catch (Exception exception) when (exception is ValidationException or DomainException)
        {
            activity?.SetStatus(ActivityStatusCode.Error);
            var code = (exception as DomainException)?.Error.Code ?? "validation-failed";

            Record(started, code);
            LogRejected(_kind, _name, code);

            throw;
        }
        // SqlClient reports a cancelled statement as a failed one, which would end in a 500 instead of a timeout.
        catch (Exception exception) when (ct.IsCancellationRequested && exception.GetBaseException() is SqlException)
        {
            activity?.SetStatus(ActivityStatusCode.Error);
            Record(started, "cancelled");

            throw new OperationCanceledException(exception.Message, exception, ct);
        }
        catch (Exception exception)
        {
            activity?.AddException(exception);
            activity?.SetStatus(ActivityStatusCode.Error);
            Record(started, "failed");
            LogFailed(_kind, _name, exception.GetType().Name);

            throw;
        }
    }

    // Error codes are a fixed set, so they are safe as a tag.
    private static void Record(long started, string outcome) => TelemetryConstants.MessageDuration.Record(
        Stopwatch.GetElapsedTime(started).TotalSeconds,
        new TagList { { "kind", _kind }, { "name", _name }, { "outcome", outcome } });

    private void LogPayload(TMessage message)
    {
        if (logger.IsEnabled(LogLevel.Debug))
        {
            // The LoggerMessage generator formats arguments with ToString, which ignores [LogMasked].
#pragma warning disable CA1848
            logger.LogDebug("Handling {MessageName}: {@Message}", _name, message);
#pragma warning restore CA1848
        }
    }

    [LoggerMessage(LogLevel.Information, "Handled {Kind} {MessageName} in {ElapsedMilliseconds:0.0} ms")]
    private partial void LogHandled(string kind, string messageName, double elapsedMilliseconds);

    [LoggerMessage(LogLevel.Information, "Rejected {Kind} {MessageName} with {Code}")]
    private partial void LogRejected(string kind, string messageName, string code);

    [LoggerMessage(LogLevel.Warning, "Failed {Kind} {MessageName} with {ExceptionType}")]
    private partial void LogFailed(string kind, string messageName, string exceptionType);
}
