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
    Denied,
    Disconnected
}

// Keeps listening to one scope of the live feed.
public sealed partial class FeedConnection(HubConnection connection, ILogger<FeedConnection> logger) : IAsyncDisposable
{
    private FeedScope _scope = null!;

    public event Func<ProjectEvent, Task>? Received;

    public event Func<NotificationMessage, Task>? NotificationReceived;

    public event Func<FeedStatus, Task>? StatusChanged;

    public async Task StartAsync(FeedScope scope, CancellationToken cancellationToken)
    {
        _scope = scope;

        connection.On<FeedMessage>(nameof(IFeedClient.ReceiveEvent), ReceiveAsync);
        connection.On<NotificationMessage>(nameof(IFeedClient.ReceiveNotification), message => NotificationReceived?.Invoke(message) ?? Task.CompletedTask);
        connection.Reconnecting += _ => SetStatusAsync(FeedStatus.Reconnecting);
        connection.Closed += _ => SetStatusAsync(FeedStatus.Disconnected);
        // The server forgets group membership with the old connection.
        connection.Reconnected += _ => JoinAsync(CancellationToken.None);

        try
        {
            await connection.StartAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogConnectFailed(exception);
            await SetStatusAsync(FeedStatus.Disconnected);
            return;
        }

        await JoinAsync(cancellationToken);
    }

    public ValueTask DisposeAsync()
    {
        Received = null;
        NotificationReceived = null;
        StatusChanged = null;

        return connection.DisposeAsync();
    }

    private async Task JoinAsync(CancellationToken cancellationToken)
    {
        try
        {
            await connection.InvokeCoreAsync(_scope.Method, _scope.Arguments, cancellationToken);
            await SetStatusAsync(FeedStatus.Live);
        }
        catch (HubException exception)
        {
            LogJoinFailed(exception);
            await SetStatusAsync(FeedStatus.Denied);
        }
        catch (InvalidOperationException exception)
        {
            // The connection was lost again. Reconnecting joins once more.
            LogJoinFailed(exception);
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
