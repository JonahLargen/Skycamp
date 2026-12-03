using Skycamp.ApiService.Messaging;

namespace Skycamp.ApiService.BackgroundServices;

// Publishes right after a commit. The recurring Hangfire job covers retries, other instances and lost signals.
public sealed partial class OutboxSignalListener(
    OutboxSignal signal,
    IServiceScopeFactory scopeFactory,
    ILogger<OutboxSignalListener> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await signal.WaitAsync(stoppingToken);

                await using var scope = scopeFactory.CreateAsyncScope();

                await scope.ServiceProvider.GetRequiredService<OutboxPublisher>().PublishPendingAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                LogPublishFailed(exception);
            }
        }
    }

    [LoggerMessage(LogLevel.Error, "Publishing after a commit failed")]
    private partial void LogPublishFailed(Exception exception);
}
