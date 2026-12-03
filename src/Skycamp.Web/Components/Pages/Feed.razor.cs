using Skycamp.Contracts.Events;
using Skycamp.Web.Components.Common;
using Skycamp.Web.Services;

namespace Skycamp.Web.Components.Pages;

public sealed partial class Feed(
    FeedConnectionFactory connections,
    RecentActivityLoader loader,
    WorkspaceContext workspaces,
    TimeZoneService timeZone)
{
    private const int MaxEvents = 200;
    private const int MaxEarlier = 20;

    // Newest first.
    private readonly List<ProjectEvent> _events = [];
    private readonly HashSet<Guid> _deleted = [];
    private LoadState<RecentActivity> _earlier = LoadState.Loading<RecentActivity>();
    private FeedConnection? _connection;
    private FeedStatus _status;
    private Guid? _workspaceId;

    private WorkspaceContext Workspaces => workspaces;

    private TimeZoneService TimeZone => timeZone;

    private (string Text, ChipTone Tone) Status => _status switch
    {
        FeedStatus.Connecting => ("Connecting", ChipTone.Neutral),
        FeedStatus.Live => ("Live", ChipTone.Success),
        FeedStatus.Reconnecting => ("Reconnecting", ChipTone.Neutral),
        _ => ("No access", ChipTone.Danger)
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
        _deleted.Clear();

        _earlier = LoadState.Loading<RecentActivity>();

        var loading = LoadEarlierAsync();
        var connecting = ConnectAsync();

        // Connecting takes as long as the hub is away, and the list does not have to wait for it.
        await loading;
        StateHasChanged();
        await connecting;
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

        _connection.Resumed += () => InvokeAsync(LoadMissedAsync);

        await _connection.StartAsync(FeedScope.Workspace(workspace.Id), Disposed);
    }

    private async Task LoadEarlierAsync()
    {
        if (workspaces.Current is not { } workspace)
        {
            return;
        }

        var result = await loader.LoadAsync(workspace.Id, MaxEarlier, Disposed);

        // A failed refresh leaves the last known list on screen.
        if (workspace.Id == _workspaceId && (result.IsSuccess || _earlier.Data is null))
        {
            _earlier = LoadState.From(result);
        }
    }

    // The list has what happened while the hub was away, along with the events shown as live until then.
    private async Task LoadMissedAsync()
    {
        var shown = _events.ToList();

        await LoadEarlierAsync();

        _events.RemoveAll(shown.Contains);
        StateHasChanged();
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

        if (item is ProjectDeletedEventV1)
        {
            _deleted.Add(item.ProjectId);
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
