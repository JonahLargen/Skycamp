using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.FluentUI.AspNetCore.Components;
using Skycamp.Web.Api;
using Skycamp.Web.Api.Projects;
using Skycamp.Web.Api.Todos;
using Skycamp.Web.Authentication;
using Skycamp.Web.Components.Common;
using Skycamp.Web.Components.Todos;
using Skycamp.Web.Services;

namespace Skycamp.Web.Components.Pages;

public sealed partial class HomeDashboard(
    DashboardLoader loader,
    TodosApiClient todosClient,
    WorkspaceContext workspaces,
    TimeZoneService timeZone,
    IToastService toasts)
{
    private const int MaxHighlighted = 5;

    private readonly HashSet<Guid> _pending = [];
    private LoadState<Dashboard> _state = LoadState.Loading<Dashboard>();
    private Guid? _loadedWorkspaceId;
    private string? _announcement;
    private string _userId = "";
    private string? _firstName;

    [PersistentState]
    public Dashboard? Prerendered { get; set; }

    [CascadingParameter]
    private Task<AuthenticationState> AuthenticationState { get; set; } = null!;

    private WorkspaceContext Workspaces => workspaces;

    private TimeZoneService TimeZone => timeZone;

    private string Greeting
    {
        get
        {
            var greeting = timeZone.Now.Hour switch
            {
                < 12 => "Good morning",
                < 18 => "Good afternoon",
                _ => "Good evening"
            };

            return _firstName is null ? greeting : $"{greeting}, {_firstName}";
        }
    }

    private string? Summary
    {
        get
        {
            if (_state.Data is not { } dashboard || workspaces.Current is not { } workspace)
            {
                return null;
            }

            var overdue = dashboard.Todos.Count(item => TodoGroups.GetState(item.Todo, timeZone.Today) == DueState.Overdue);

            return overdue switch
            {
                0 => $"Nothing is overdue in {workspace.Name}.",
                1 => $"One of your todos is overdue in {workspace.Name}.",
                _ => $"{overdue} of your todos are overdue in {workspace.Name}."
            };
        }
    }

    protected override async Task OnInitializedAsync()
    {
        workspaces.Changed += OnWorkspaceChanged;

        var user = (await AuthenticationState).User;
        _userId = user.FindFirst(SessionClaims.AppUserId)?.Value ?? "";
        _firstName = user.Identity?.Name?.Split(' ')[0];

        await workspaces.EnsureLoadedAsync();

        if (Prerendered is { } prerendered)
        {
            Prerendered = null;
            _loadedWorkspaceId = workspaces.Current?.Id;
            _state = LoadState.Ready(prerendered);
            return;
        }

        await LoadIfNeededAsync();

        if (!RendererInfo.IsInteractive)
        {
            Prerendered = _state.Data;
        }
    }

    private static bool HasFavorites(Dashboard dashboard) => dashboard.Projects.Any(project => project.IsFavorite);

    private static IEnumerable<ProjectItem> Highlighted(Dashboard dashboard) =>
        dashboard.Projects.Where(project => project.IsFavorite || !HasFavorites(dashboard)).Take(MaxHighlighted);

    private void OnWorkspaceChanged() => _ = InvokeAsync(async () =>
    {
        await LoadIfNeededAsync();
        StateHasChanged();
    });

    private async Task LoadIfNeededAsync()
    {
        if (_loadedWorkspaceId is null || _loadedWorkspaceId != workspaces.Current?.Id)
        {
            await LoadAsync();
        }
    }

    private async Task LoadAsync()
    {
        _state = LoadState.Loading<Dashboard>();

        if (workspaces.Workspaces is null)
        {
            await workspaces.ReloadAsync();
        }

        if (workspaces.Current is not { } workspace)
        {
            if (workspaces.Error is { } error)
            {
                _state = LoadState.Failed<Dashboard>(error);
            }

            return;
        }

        _loadedWorkspaceId = workspace.Id;

        var result = await loader.LoadAsync(workspace.Id, _userId, timeZone.Today, Disposed);

        if (_loadedWorkspaceId == workspace.Id)
        {
            _state = LoadState.From(result);
        }
    }

    // Shows the new state at once and takes it back when the API refuses.
    private async Task ToggleAsync(DashboardTodo item)
    {
        if (!_pending.Add(item.Todo.Id))
        {
            return;
        }

        try
        {
            Replace(item, item.Todo with { IsCompleted = !item.Todo.IsCompleted });

            var result = await todosClient.ToggleCompleteAsync(item.Todo.Id, item.Todo.Version, Disposed);

            if (!result.IsSuccess)
            {
                Replace(item, item.Todo);
                toasts.ShowError(result.Error.Kind == ApiErrorKind.Stale ? $"“{item.Todo.Text}” was changed by someone else." : result.Error.Message);

                if (result.Error.Kind is ApiErrorKind.Stale or ApiErrorKind.NotFound)
                {
                    await LoadAsync();
                }

                return;
            }

            _announcement = $"{item.Todo.Text} {(result.Data.IsCompleted ? "completed" : "reopened")}.";

            // The next change needs the version that this one produced.
            var latest = await todosClient.FindAsync(item.ProjectId, item.Todo.Id, item.Todo.Text, Disposed);

            if (latest.IsSuccess)
            {
                Replace(item, latest.Data);
            }
            else
            {
                await LoadAsync();
            }
        }
        finally
        {
            _pending.Remove(item.Todo.Id);
        }
    }

    private void Replace(DashboardTodo item, TodoItem todo)
    {
        if (_state.Data is { } dashboard)
        {
            _state = LoadState.Ready(dashboard with
            {
                Todos = [.. dashboard.Todos.Select(t => t.Todo.Id == item.Todo.Id ? item with { Todo = todo } : t)]
            });
        }
    }

    protected override void Dispose(bool disposing)
    {
        workspaces.Changed -= OnWorkspaceChanged;
        base.Dispose(disposing);
    }
}
