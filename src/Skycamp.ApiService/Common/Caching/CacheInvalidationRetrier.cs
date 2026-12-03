namespace Skycamp.ApiService.Common.Caching;

// Delivers invalidations that Redis did not confirm. If the process stops first, entries live until they expire.
public sealed class CacheInvalidationRetrier(CacheGenerations generations, RedisGate redis, TimeProvider timeProvider) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1), timeProvider);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await generations.FlushAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    // Connects before the server takes requests, which would otherwise all go to the database at first.
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await redis.ConnectAsync(cancellationToken);
        await base.StartAsync(cancellationToken);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        await generations.FlushAsync(CancellationToken.None);
    }
}
