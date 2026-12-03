using FastEndpoints;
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

            LogHandled(_kind, _name, Stopwatch.GetElapsedTime(started).TotalMilliseconds);

            return result;
        }
        catch (ValidationFailureException)
        {
            activity?.SetStatus(ActivityStatusCode.Error);
            LogRejected(_kind, _name);

            throw;
        }
        catch (Exception exception)
        {
            activity?.AddException(exception);
            activity?.SetStatus(ActivityStatusCode.Error);
            LogFailed(_kind, _name, exception.GetType().Name);

            throw;
        }
    }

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

    // The failures carry the attempted values, which may be personal data.
    [LoggerMessage(LogLevel.Information, "Rejected {Kind} {MessageName}")]
    private partial void LogRejected(string kind, string messageName);

    [LoggerMessage(LogLevel.Warning, "Failed {Kind} {MessageName} with {ExceptionType}")]
    private partial void LogFailed(string kind, string messageName, string exceptionType);
}
