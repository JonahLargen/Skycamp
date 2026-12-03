using Skycamp.Contracts.Feed;
using Skycamp.Web.Api;
using Skycamp.Web.Api.Notifications;

namespace Skycamp.Web.Services;

// The notifications of the signed-in user, kept up to date by the feed hub. One per circuit.
public sealed class NotificationCenter(NotificationsApiClient apiClient, FeedConnectionFactory connections) : IAsyncDisposable
{
    private const int PageSize = 20;

    private readonly CancellationTokenSource _disposed = new();
    private FeedConnection? _connection;

    public event Func<Task>? Changed;

    // Raised for what arrives while the page is open.
    public event Func<NotificationItem, Task>? Arrived;

    public bool IsReconnecting { get; private set; }

    public int UnreadCount { get; private set; }

    // Newest first. Null until the first load.
    public List<NotificationItem>? Items { get; private set; }

    public ApiError? Error { get; private set; }

    public string? NextCursor { get; private set; }

    public async Task StartAsync()
    {
        if (_connection is not null)
        {
            return;
        }

        _connection = connections.Create();
        _connection.NotificationReceived += ReceiveAsync;
        // Pushes are best effort, so what was missed is read again whenever the connection was away.
        _connection.Resumed += () => Items is null ? RefreshCountAsync() : LoadAsync();
        _connection.StatusChanged += status =>
        {
            IsReconnecting = status == FeedStatus.Reconnecting;
            return NotifyAsync();
        };

        await RefreshCountAsync();
        await _connection.StartAsync(FeedScope.Notifications, _disposed.Token);
    }

    public async Task LoadAsync()
    {
        var result = await apiClient.ListAsync(PageSize, cancellationToken: _disposed.Token);

        Error = result.Error;

        if (result.IsSuccess)
        {
            Items = result.Data.Notifications;
            NextCursor = result.Data.NextCursor;
        }

        await RefreshCountAsync();
    }

    public async Task<ApiResult> LoadMoreAsync()
    {
        if (Items is null || NextCursor is null)
        {
            return ApiResult.Success;
        }

        var result = await apiClient.ListAsync(PageSize, NextCursor, _disposed.Token);

        if (result.IsSuccess)
        {
            Items = [.. Items, .. result.Data.Notifications.ExceptBy(Items.Select(item => item.Id), item => item.Id)];
            NextCursor = result.Data.NextCursor;
        }

        return result;
    }

    // Shows the notification as read at once. A refusal shows on the next load.
    public async Task MarkReadAsync(NotificationItem item)
    {
        if (item.IsRead)
        {
            return;
        }

        Items = Items?.Select(other => other.Id == item.Id ? other with { IsRead = true } : other).ToList();
        UnreadCount = Math.Max(0, UnreadCount - 1);
        await NotifyAsync();

        await apiClient.MarkReadAsync(item.Id, _disposed.Token);
    }

    public async Task<ApiResult> MarkAllReadAsync()
    {
        var result = await apiClient.MarkAllReadAsync(_disposed.Token);

        if (result.IsSuccess)
        {
            Items = Items?.Select(item => item with { IsRead = true }).ToList();
            UnreadCount = 0;
            await NotifyAsync();
        }

        return result;
    }

    public async ValueTask DisposeAsync()
    {
        await _disposed.CancelAsync();

        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }

        _disposed.Dispose();
    }

    private async Task ReceiveAsync(NotificationMessage message)
    {
        if (Items?.Any(item => item.Id == message.Id) == true)
        {
            return;
        }

        var arrived = NotificationItem.From(message);
        Items?.Insert(0, arrived);
        UnreadCount++;

        await NotifyAsync();

        if (Arrived is { } handler)
        {
            await handler(arrived);
        }
    }

    private async Task RefreshCountAsync()
    {
        var result = await apiClient.CountUnreadAsync(_disposed.Token);

        if (result.IsSuccess)
        {
            UnreadCount = result.Data.Count;
        }

        await NotifyAsync();
    }

    private Task NotifyAsync() => Changed?.Invoke() ?? Task.CompletedTask;
}
