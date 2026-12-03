using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.FluentUI.AspNetCore.Components;
using Skycamp.Web.Api;
using Skycamp.Web.Api.Projects;
using Skycamp.Web.Api.Todos;
using Skycamp.Web.Authentication;
using Skycamp.Web.Components.Comments;
using Skycamp.Web.Components.Common;
using Skycamp.Web.Components.Forms;
using Skycamp.Web.Components.Todos;
using Skycamp.Web.Services;

namespace Skycamp.Web.Components.Projects;

public sealed partial class ProjectTodos(
    TodosApiClient todosClient,
    TimeZoneService timeZone,
    IDialogService dialogs,
    IToastService toasts)
{
    private static readonly TimeSpan _searchDelay = TimeSpan.FromMilliseconds(300);

    private readonly HashSet<Guid> _pending = [];
    private LoadState<TodoPage> _state = LoadState.Loading<TodoPage>();
    private bool _showCompleted;
    private bool _mineOnly;
    private bool _loadingMore;
    private string? _search;
    private string? _userId;
    private string? _announcement;
    private Guid? _shownTodoId;
    private int _requestVersion;
    private int _searchVersion;

    [Parameter, EditorRequired]
    public ProjectDetails Project { get; set; } = null!;

    // Notifications link to a todo.
    [SupplyParameterFromQuery(Name = "todo")]
    private Guid? LinkedTodoId { get; set; }

    [PersistentState]
    public TodoPage? Prerendered { get; set; }

    [CascadingParameter]
    private Task<AuthenticationState> AuthenticationState { get; set; } = null!;

    private TimeZoneService TimeZone => timeZone;

    private bool CanEdit => Project.ArchivedUtc is null && Roles.CanContribute(Project.RoleName);

    private bool IsFiltered => _mineOnly || !string.IsNullOrWhiteSpace(_search);

    private TodoQuery Query => new()
    {
        Status = _showCompleted ? TodoStatus.Completed : TodoStatus.Open,
        Sort = _showCompleted ? TodoSort.Created : TodoSort.DueDate,
        Descending = _showCompleted,
        AssigneeId = _mineOnly ? _userId : null,
        Search = _search
    };

    protected override async Task OnInitializedAsync()
    {
        _userId = (await AuthenticationState).User.FindFirst(SessionClaims.AppUserId)?.Value;

        if (Prerendered is { } prerendered)
        {
            Prerendered = null;
            _state = LoadState.Ready(prerendered);
            return;
        }

        await ReloadAsync();

        if (!RendererInfo.IsInteractive)
        {
            Prerendered = _state.Data;
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (LinkedTodoId is { } todoId && todoId != _shownTodoId && _state.Data is not null)
        {
            _shownTodoId = todoId;
            var linked = _state.Data.Todos.FirstOrDefault(todo => todo.Id == todoId);

            if (linked is null)
            {
                var found = await todosClient.FindAsync(Project.Id, todoId, "", Disposed);

                if (!found.IsSuccess)
                {
                    toasts.ShowError(found.Error.Message);
                    return;
                }

                linked = found.Data;
            }

            await ShowCommentsAsync(linked);
        }
    }

    private static string Pressed(bool value) => value ? "true" : "false";

    private async Task ReloadAsync()
    {
        var version = ++_requestVersion;

        // Error states give way to the skeleton, while a list stays on screen until the new one is there.
        if (_state.Data is null)
        {
            _state = LoadState.Loading<TodoPage>();
        }

        var result = await todosClient.ListAsync(Project.Id, Query, cancellationToken: Disposed);

        if (version == _requestVersion)
        {
            _state = LoadState.From(result);
        }
    }

    private async Task LoadMoreAsync()
    {
        if (_state.Data is not { NextCursor: { } cursor } page)
        {
            return;
        }

        var version = _requestVersion;
        _loadingMore = true;
        var result = await todosClient.ListAsync(Project.Id, Query, cursor, Disposed);
        _loadingMore = false;

        if (version != _requestVersion)
        {
            return;
        }

        if (result.IsSuccess)
        {
            _state = LoadState.Ready(new TodoPage([.. page.Todos, .. result.Data.Todos], result.Data.NextCursor));
            _announcement = $"{result.Data.Todos.Count} more todos loaded.";
        }
        else
        {
            toasts.ShowError(result.Error.Message);
        }
    }

    private async Task ShowAsync(bool completed)
    {
        if (_showCompleted != completed)
        {
            _showCompleted = completed;
            _state = LoadState.Loading<TodoPage>();
            await ReloadAsync();
        }
    }

    private async Task ToggleMineAsync()
    {
        _mineOnly = !_mineOnly;
        await ReloadAsync();
    }

    private async Task OnSearchAsync()
    {
        var version = ++_searchVersion;

        await Task.Delay(_searchDelay, Disposed);

        if (version == _searchVersion)
        {
            await ReloadAsync();
        }
    }

    // Shows the new state at once and takes it back when the API refuses.
    private async Task ToggleAsync(TodoItem todo)
    {
        if (!_pending.Add(todo.Id))
        {
            return;
        }

        try
        {
            Replace(todo with { IsCompleted = !todo.IsCompleted });

            var result = await todosClient.ToggleCompleteAsync(todo.Id, todo.Version, Disposed);

            if (!result.IsSuccess)
            {
                Replace(todo);
                toasts.ShowError(result.Error.Kind == ApiErrorKind.Stale ? $"“{todo.Text}” was changed by someone else." : result.Error.Message);

                if (result.Error.Kind is ApiErrorKind.Stale or ApiErrorKind.NotFound)
                {
                    await ReloadAsync();
                }

                return;
            }

            _announcement = $"{todo.Text} {(result.Data.IsCompleted ? "completed" : "reopened")}.";

            // The next change needs the version that this one produced.
            var latest = await todosClient.FindAsync(Project.Id, todo.Id, todo.Text, Disposed);

            if (latest.IsSuccess)
            {
                Replace(latest.Data);
            }
            else
            {
                await ReloadAsync();
            }
        }
        finally
        {
            _pending.Remove(todo.Id);
        }
    }

    private void Replace(TodoItem todo)
    {
        if (_state.Data is { } page)
        {
            _state = LoadState.Ready(page with { Todos = [.. page.Todos.Select(t => t.Id == todo.Id ? todo : t)] });
        }
    }

    private async Task ShowCommentsAsync(TodoItem todo) => await dialogs.ShowAsync<CommentsDialog>(
        new CommentsContent(Project, todo.Id, todo.Text, todo.Notes),
        "Comments",
        "40rem");

    private async Task AddAsync()
    {
        if (await dialogs.ShowAsync<TodoEditor>(new TodoEditorContent(Project.Id, null, Project.Users), "New todo"))
        {
            toasts.ShowSuccess("The todo was added.");
            _showCompleted = false;
            await ReloadAsync();
        }
    }

    private async Task EditAsync(TodoItem todo)
    {
        if (await dialogs.ShowAsync<TodoEditor>(new TodoEditorContent(Project.Id, todo, Project.Users), "Edit todo"))
        {
            toasts.ShowSuccess("The todo was saved.");
            await ReloadAsync();
        }
    }

    private async Task DeleteAsync(TodoItem todo)
    {
        var confirmed = await dialogs.ConfirmAsync(
            "Delete this todo?",
            $"“{todo.Text}” is deleted for everyone. This cannot be undone.",
            "Delete todo",
            cancellationToken => todosClient.DeleteAsync(todo.Id, todo.Version, cancellationToken));

        if (confirmed)
        {
            toasts.ShowSuccess("The todo was deleted.");
            await ReloadAsync();
        }
    }
}
