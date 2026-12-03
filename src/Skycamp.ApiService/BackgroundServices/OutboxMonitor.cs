using Microsoft.Extensions.Options;
using Skycamp.ApiService.Messaging;

namespace Skycamp.ApiService.BackgroundServices;

// Observable gauges are read synchronously, so the backlog is sampled here.
public sealed partial class OutboxMonitor(
    IServiceScopeFactory scopeFactory,
    MessagingMetrics metrics,
    IOptions<OutboxOptions> options,
    TimeProvider timeProvider,
    ILogger<OutboxMonitor> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.MonitorInterval, timeProvider);

        try
        {
            do
            {
                await SampleAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task SampleAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var store = scope.ServiceProvider.GetRequiredService<OutboxStore>();

            metrics.RecordBacklog(await store.GetBacklogAsync(cancellationToken));
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogSampleFailed(exception);
        }
    }

    [LoggerMessage(LogLevel.Warning, "Reading the outbox backlog failed")]
    private partial void LogSampleFailed(Exception exception);
}
