using Microsoft.Extensions.Options;
using Polly;
using Polly.CircuitBreaker;
using Polly.Timeout;
using StackExchange.Redis;

namespace Skycamp.ApiService.Common.Caching;

// Bounds every Redis call and stops making them for a while after repeated failures.
public sealed partial class RedisGate
{
    private readonly Lazy<Task<IDatabase>> _database;
    private readonly ResiliencePipeline _pipeline;
    private readonly ILogger<RedisGate> _logger;

    public RedisGate(IServiceProvider services, IOptions<CacheOptions> options, TimeProvider timeProvider, ILogger<RedisGate> logger)
    {
        // Creating the multiplexer blocks until the first connection attempt ends, so it must not occupy request threads.
        _database = new Lazy<Task<IDatabase>>(() => Task.Factory.StartNew(
            () => services.GetRequiredService<IConnectionMultiplexer>().GetDatabase(),
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default));
        _logger = logger;

        _pipeline = new ResiliencePipelineBuilder { TimeProvider = timeProvider }
            .AddCircuitBreaker(new CircuitBreakerStrategyOptions
            {
                MinimumThroughput = 3,
                FailureRatio = 0.5,
                SamplingDuration = TimeSpan.FromSeconds(10),
                BreakDuration = options.Value.RedisBreakDuration,
                ShouldHandle = new PredicateBuilder().Handle<Exception>(IsUnavailable),
                OnOpened = _ =>
                {
                    LogOpened();
                    return default;
                },
                OnClosed = _ =>
                {
                    LogClosed();
                    return default;
                }
            })
            .AddTimeout(options.Value.RedisTimeout)
            .Build();
    }

    public Task ConnectAsync(CancellationToken ct) => _database.Value.WaitAsync(ct);

    public async Task<(bool IsAvailable, T? Value)> TryAsync<T>(Func<IDatabase, Task<T>> operation, CancellationToken ct)
    {
        try
        {
            // The client takes no cancellation token, so an operation that times out keeps running unobserved.
            return (true, await _pipeline.ExecuteAsync(
                static async (state, token) => await state.operation(await state.database.Value.WaitAsync(token)).WaitAsync(token),
                (operation, database: _database),
                ct));
        }
        catch (Exception exception) when (IsUnavailable(exception) || exception is BrokenCircuitException)
        {
            LogFailed(exception.GetType().Name);

            return default;
        }
    }

    private static bool IsUnavailable(Exception exception) =>
        exception is RedisException or TimeoutException or TimeoutRejectedException or ObjectDisposedException;

    [LoggerMessage(LogLevel.Debug, "Redis operation failed with {ExceptionType}")]
    private partial void LogFailed(string exceptionType);

    [LoggerMessage(LogLevel.Warning, "Redis is unavailable, reading from the database instead")]
    private partial void LogOpened();

    [LoggerMessage(LogLevel.Information, "Redis is available again")]
    private partial void LogClosed();
}
