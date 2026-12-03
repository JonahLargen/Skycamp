using Microsoft.AspNetCore.SignalR.Client;
using Skycamp.Web.Services;
using Skycamp.Web.Tests.Support;
using System.Collections.Concurrent;

namespace Skycamp.Web.Tests;

public sealed class FeedConnectionTests : IAsyncDisposable
{
    private static readonly Guid _projectId = Guid.Parse("7f0d1c00-0000-4000-8000-000000000011");
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(60);

    private readonly FeedServer _server = new();
    private readonly ConcurrentQueue<string> _log = new();
    private readonly FeedConnection _feed;

    public FeedConnectionTests()
    {
        _feed = _server.CreateConnection();
        _feed.StatusChanged += status => Log(status.ToString());
        _feed.Resumed += () => Log("Resumed");
    }

    public async ValueTask DisposeAsync()
    {
        await _feed.DisposeAsync();
        await _server.DisposeAsync();
    }

    [Fact]
    public async Task First_connection_does_not_count_as_resumed()
    {
        await _server.StartAsync();

        await StartFeedAsync();

        Assert.Equal(["Live"], _log);
    }

    [Fact]
    public async Task Feed_returns_after_an_outage_of_many_attempts_and_says_so()
    {
        await _server.StartAsync();
        await StartFeedAsync();

        await _server.StopAsync();
        await WaitForAsync(() => _log.Contains("Reconnecting"));
        // The default policy would have given up.
        await WaitForAsync(() => _server.Attempts > 5);
        await _server.StartAsync();

        await WaitForAsync(() => _log.Contains("Resumed"));
        Assert.Equal(["Live", "Reconnecting", "Live", "Resumed"], Collapse());
    }

    [Fact]
    public async Task Feed_that_starts_during_an_outage_connects_later()
    {
        var starting = StartFeedAsync();
        await WaitForAsync(() => _log.Contains("Reconnecting"));
        await _server.StartAsync();

        await starting;

        Assert.Equal(["Reconnecting", "Live", "Resumed"], Collapse());
    }

    [Fact]
    public async Task Leaving_the_page_stops_the_attempts()
    {
        var starting = StartFeedAsync();
        await WaitForAsync(() => _log.Contains("Reconnecting"));

        await _feed.DisposeAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => starting);
    }

    [Fact]
    public async Task Refused_scope_is_denied_and_not_retried()
    {
        await _server.StartAsync();

        await _feed.StartAsync(FeedScope.Workspace(_projectId), TestContext.Current.CancellationToken).WaitAsync(_timeout, TestContext.Current.CancellationToken);

        Assert.Equal(["Denied"], _log);
    }

    [Fact]
    public void Delays_grow_to_a_limit_and_never_end()
    {
        var policy = new FeedRetryPolicy();

        Assert.InRange(Delay(0), TimeSpan.FromSeconds(0.5), TimeSpan.FromSeconds(1));
        Assert.InRange(Delay(3), TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(8));
        Assert.InRange(Delay(5), TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(30));
        Assert.InRange(Delay(long.MaxValue), TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(30));

        TimeSpan Delay(long attempts) => policy.NextRetryDelay(new RetryContext { PreviousRetryCount = attempts })!.Value;
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(_timeout);

        while (!condition())
        {
            await Task.Delay(10, timeout.Token);
        }
    }

    private Task StartFeedAsync() =>
        _feed.StartAsync(FeedScope.Project(_projectId), TestContext.Current.CancellationToken).WaitAsync(_timeout, TestContext.Current.CancellationToken);

    // Every failed attempt of the first connection reports the same status.
    private List<string> Collapse()
    {
        var entries = _log.ToList();

        return [.. entries.Where((entry, index) => index == 0 || entries[index - 1] != entry)];
    }

    private Task Log(string entry)
    {
        _log.Enqueue(entry);

        return Task.CompletedTask;
    }
}
