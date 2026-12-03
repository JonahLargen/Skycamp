using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Skycamp.Contracts.Events;
using Skycamp.Contracts.Feed;
using Skycamp.Contracts.Serialization;
using System.Text;

namespace Skycamp.Web.Services;

public enum FeedStatus
{
    Connecting,
    Live,
    Reconnecting,
    Denied
}

// Keeps listening to one scope of the live feed until it is disposed.
public sealed partial class FeedConnection(HubConnection connection, IRetryPolicy retryPolicy, ILogger<FeedConnection> logger) : IAsyncDisposable
{
    private readonly CancellationTokenSource _disposed = new();
    private FeedScope _scope = null!;

    public event Func<ProjectEvent, Task>? Received;

    public event Func<NotificationMessage, Task>? NotificationReceived;

    public event Func<FeedStatus, Task>? StatusChanged;

    // Raised once the feed is live again. What happened meanwhile was missed.
    public event Func<Task>? Resumed;

    // Returns when the feed is live or denied.
    public async Task StartAsync(FeedScope scope, CancellationToken cancellationToken)
    {
        _scope = scope;

        connection.On<FeedMessage>(nameof(IFeedClient.ReceiveEvent), ReceiveAsync);
        connection.On<NotificationMessage>(nameof(IFeedClient.ReceiveNotification), message => NotificationReceived?.Invoke(message) ?? Task.CompletedTask);
        connection.Reconnecting += _ => SetStatusAsync(FeedStatus.Reconnecting);
        // The server forgets group membership with the old connection.
        connection.Reconnected += _ => JoinAsync(isResumed: true);
        // Also raised when the server closes the connection for good, so this starts over.
        connection.Closed += OnClosedAsync;

        using var stopped = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _disposed.Token);
        await ConnectAsync(isResumed: false, stopped.Token);
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed.IsCancellationRequested)
        {
            return;
        }

        Received = null;
        NotificationReceived = null;
        StatusChanged = null;
        Resumed = null;

        await _disposed.CancelAsync();
        await connection.DisposeAsync();
        _disposed.Dispose();
    }

    private async Task OnClosedAsync(Exception? exception)
    {
        if (_disposed.IsCancellationRequested)
        {
            return;
        }

        try
        {
            await ConnectAsync(isResumed: true, _disposed.Token);
        }
        catch (Exception stopped) when (stopped is OperationCanceledException or ObjectDisposedException)
        {
            // The page was left while it was connecting.
        }
    }

    // Automatic reconnects only begin after the first connection.
    private async Task ConnectAsync(bool isResumed, CancellationToken cancellationToken)
    {
        for (var attempt = 0L; ; attempt++)
        {
            try
            {
                await connection.StartAsync(cancellationToken);
                await JoinAsync(isResumed || attempt > 0);
                return;
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                LogConnectFailed(exception);
                await SetStatusAsync(FeedStatus.Reconnecting);

                var retry = new RetryContext { PreviousRetryCount = attempt, RetryReason = exception };
                await Task.Delay(retryPolicy.NextRetryDelay(retry) ?? TimeSpan.Zero, cancellationToken);
            }
        }
    }

    private async Task JoinAsync(bool isResumed)
    {
        try
        {
            await connection.InvokeCoreAsync(_scope.Method, _scope.Arguments, _disposed.Token);
        }
        catch (HubException exception)
        {
            LogJoinFailed(exception);
            await SetStatusAsync(FeedStatus.Denied);
            return;
        }
        catch (Exception exception) when (connection.State != HubConnectionState.Connected || _disposed.IsCancellationRequested)
        {
            // The connection was lost again. Reconnecting joins once more.
            LogJoinFailed(exception);
            return;
        }

        await SetStatusAsync(FeedStatus.Live);

        if (isResumed && Resumed is { } resumed)
        {
            await resumed();
        }
    }

    private Task ReceiveAsync(FeedMessage message) =>
        IntegrationEventSerializer.IsKnownType(message.Type)
        && IntegrationEventSerializer.Deserialize(message.Type, Encoding.UTF8.GetBytes(message.Payload)) is ProjectEvent projectEvent
        && Received is { } received
            ? received(projectEvent)
            : Task.CompletedTask;

    private Task SetStatusAsync(FeedStatus status) => StatusChanged?.Invoke(status) ?? Task.CompletedTask;

    [LoggerMessage(LogLevel.Warning, "Could not connect to the live feed")]
    private partial void LogConnectFailed(Exception exception);

    [LoggerMessage(LogLevel.Warning, "Could not join the live feed")]
    private partial void LogJoinFailed(Exception exception);
}
