using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Skycamp.Contracts.Events;
using Skycamp.Web.Authentication;
using Skycamp.Web.Components.Common;
using Skycamp.Web.Services;

namespace Skycamp.Web.Components.Pages;

public sealed partial class Feed(
    FeedConnectionFactory connections,
    DashboardLoader loader,
    WorkspaceContext workspaces,
    TimeZoneService timeZone)
{
    private const int MaxEvents = 200;

    // Newest first.
    private readonly List<ProjectEvent> _events = [];
    private LoadState<Dashboard> _earlier = LoadState.Loading<Dashboard>();
    private FeedConnection? _connection;
    private FeedStatus _status;
    private Guid? _workspaceId;

    [CascadingParameter]
    private Task<AuthenticationState> AuthenticationState { get; set; } = null!;

    private WorkspaceContext Workspaces => workspaces;

    private TimeZoneService TimeZone => timeZone;

    private (string Text, ChipTone Tone) Status => _status switch
    {
        FeedStatus.Connecting => ("Connecting", ChipTone.Neutral),
        FeedStatus.Live => ("Live", ChipTone.Success),
        FeedStatus.Reconnecting => ("Reconnecting", ChipTone.Warning),
        FeedStatus.Denied => ("No access", ChipTone.Danger),
        _ => ("Disconnected", ChipTone.Danger)
    };

    protected override void OnInitialized() => workspaces.Changed += OnWorkspaceChanged;

    // Live events need the circuit, so there is nothing to prerender.
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            await workspaces.EnsureLoadedAsync();
            await ShowWorkspaceAsync();
        }
    }

    private void OnWorkspaceChanged() => _ = InvokeAsync(ShowWorkspaceAsync);

    private async Task ShowWorkspaceAsync()
    {
        if (_workspaceId == workspaces.Current?.Id)
        {
            return;
        }

        _workspaceId = workspaces.Current?.Id;
        _events.Clear();

        await Task.WhenAll(ConnectAsync(), LoadEarlierAsync());
        StateHasChanged();
    }

    private async Task ConnectAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }

        if (workspaces.Current is not { } workspace)
        {
            return;
        }

        _status = FeedStatus.Connecting;
        _connection = connections.Create();
        _connection.Received += item => InvokeAsync(() => Add(item));
        _connection.StatusChanged += status => InvokeAsync(() =>
        {
            _status = status;
            StateHasChanged();
        });

        await _connection.StartAsync(FeedScope.Workspace(workspace.Id), Disposed);
    }

    private async Task LoadEarlierAsync()
    {
        if (workspaces.Current is not { } workspace)
        {
            return;
        }

        _earlier = LoadState.Loading<Dashboard>();

        var userId = (await AuthenticationState).User.FindFirst(SessionClaims.AppUserId)?.Value ?? "";

        _earlier = LoadState.From(await loader.LoadAsync(workspace.Id, userId, timeZone.Today, Disposed));
    }

    // Sorting a column is not worth a line, and moving a card to the done column is announced as a completion.
    private static bool IsNews(ProjectEvent item) =>
        item is not TodoMovedEventV1 moved || (moved.FromColumnId != moved.ToColumnId && !moved.ChangedCompletion);

    private void Add(ProjectEvent item)
    {
        // Delivery is at least once.
        if (!IsNews(item) || _events.Any(known => known.EventId == item.EventId))
        {
            return;
        }

        _events.Insert(0, item);

        if (_events.Count > MaxEvents)
        {
            _events.RemoveAt(MaxEvents);
        }

        StateHasChanged();
    }

    public async ValueTask DisposeAsync()
    {
        workspaces.Changed -= OnWorkspaceChanged;
        Dispose();

        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }
    }
}
