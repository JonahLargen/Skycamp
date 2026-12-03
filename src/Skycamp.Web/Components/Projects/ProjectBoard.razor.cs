using Microsoft.AspNetCore.Components;
using Microsoft.FluentUI.AspNetCore.Components;
using Microsoft.JSInterop;
using Skycamp.Contracts.Events;
using Skycamp.Web.Api;
using Skycamp.Web.Api.Boards;
using Skycamp.Web.Api.Projects;
using Skycamp.Web.Api.Todos;
using Skycamp.Web.Components.Boards;
using Skycamp.Web.Components.Comments;
using Skycamp.Web.Components.Common;
using Skycamp.Web.Components.Forms;
using Skycamp.Web.Components.Todos;
using Skycamp.Web.Services;

namespace Skycamp.Web.Components.Projects;

public sealed partial class ProjectBoard(
    BoardsApiClient boardsClient,
    TodosApiClient todosClient,
    IDialogService dialogs,
    IToastService toasts,
    IJSRuntime jsRuntime)
{
    // Events of one change arrive together.
    private static readonly TimeSpan _refreshDelay = TimeSpan.FromMilliseconds(300);

    // Moves are sent one after the other, each based on the version that the one before it produced.
    private readonly SemaphoreSlim _sending = new(1, 1);
    private LoadState<Board> _state = LoadState.Loading<Board>();
    private FeedConnection? _listeningTo;
    private DotNetObjectReference<ProjectBoard>? _reference;
    private IJSObjectReference? _module;
    private IJSObjectReference? _dragging;
    private ElementReference _root;
    private string? _announcement;
    private Guid? _focusCardId;
    private int _pendingMoves;
    private int _refreshVersion;

    [Parameter, EditorRequired]
    public ProjectDetails Project { get; set; } = null!;

    // The live events of the project, once the page has a connection.
    [Parameter]
    public FeedConnection? Feed { get; set; }

    [PersistentState]
    public Board? Prerendered { get; set; }

    private bool CanEdit => Project.ArchivedUtc is null && Roles.CanContribute(Project.RoleName);

    private bool CanManage => Project.ArchivedUtc is null && Roles.CanManage(Project.RoleName);

    protected override void OnParametersSet() => Listen(Feed);

    protected override async Task OnInitializedAsync()
    {
        if (Prerendered is { } prerendered)
        {
            Prerendered = null;
            _state = LoadState.Ready(prerendered);
            return;
        }

        await LoadAsync();

        if (!RendererInfo.IsInteractive)
        {
            Prerendered = _state.Data;
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_state.Data is not null && _dragging is null && CanEdit && !Disposed.IsCancellationRequested)
        {
            _reference ??= DotNetObjectReference.Create(this);
            _module ??= await jsRuntime.InvokeAsync<IJSObjectReference>("import", Disposed, "./Components/Projects/ProjectBoard.razor.js");
            _dragging ??= await _module.InvokeAsync<IJSObjectReference>("connect", Disposed, _root, _reference);
        }

        if (_focusCardId is { } cardId && _module is not null)
        {
            _focusCardId = null;
            await _module.InvokeVoidAsync("focusCard", Disposed, _root, cardId);
        }
    }

    [JSInvokable]
    public async Task DropAsync(Guid cardId, Guid columnId, int index)
    {
        await MoveAsync(cardId, columnId, index);
        StateHasChanged();
    }

    private void Listen(FeedConnection? feed)
    {
        if (_listeningTo == feed)
        {
            return;
        }

        if (_listeningTo is not null)
        {
            _listeningTo.Received -= OnEventAsync;
            _listeningTo.Resumed -= RefreshAsync;
        }

        if (feed is not null)
        {
            feed.Received += OnEventAsync;
            feed.Resumed += RefreshAsync;
        }

        _listeningTo = feed;
    }

    private static List<BoardColumn> Targets(Board board, BoardColumn column) =>
        column.IsDone ? [] : [.. board.Columns.Where(other => other.Id != column.Id && !other.IsDone)];

    private async Task LoadAsync()
    {
        var result = await boardsClient.GetAsync(Project.Id, Disposed);

        // A failed refresh leaves the last known board on screen.
        if (result.IsSuccess || _state.Data is null)
        {
            _state = LoadState.From(result);
        }
    }

    private Task MoveFromMenuAsync(Guid cardId, CardPosition position)
    {
        _focusCardId = cardId;

        return MoveAsync(cardId, position.Column.Id, position.Index);
    }

    // Shows the new place at once and takes it back when the API refuses.
    private async Task MoveAsync(Guid cardId, Guid columnId, int index)
    {
        if (!CanEdit || _state.Data is not { } before || before.Move(cardId, columnId, index) is not { } after)
        {
            return;
        }

        _state = LoadState.Ready(after);
        var (column, newIndex) = after.Find(cardId)!;
        _announcement = $"{column.Cards[newIndex].Text} moved to {column.Name}, position {newIndex + 1} of {column.CardCount}.";
        StateHasChanged();

        var request = new MoveTodoRequest(
            columnId,
            newIndex > 0 ? column.Cards[newIndex - 1].Id : null,
            newIndex < column.Cards.Count - 1 ? column.Cards[newIndex + 1].Id : null);

        _pendingMoves++;
        await _sending.WaitAsync(Disposed);

        try
        {
            // An earlier move that failed has put the board back.
            if (_state.Data?.Find(cardId) is not var (current, currentIndex) || current.Id != columnId)
            {
                return;
            }

            var card = current.Cards[currentIndex];
            var result = await boardsClient.MoveAsync(cardId, card.Version, request, Disposed);

            if (result.IsSuccess)
            {
                if (_state.Data?.Find(cardId) is var (latest, latestIndex))
                {
                    _state = LoadState.Ready(_state.Data.Replace(latest.Cards[latestIndex] with { Version = result.Data.Version }));
                }

                return;
            }

            var message = result.Error.Kind == ApiErrorKind.Stale ? $"“{card.Text}” was changed by someone else." : result.Error.Message;
            _state = LoadState.Ready(before);
            _announcement = $"{card.Text} was not moved. {message}";
            toasts.ShowError(message);
            await LoadAsync();
        }
        finally
        {
            _pendingMoves--;
            _sending.Release();
        }
    }

    private async Task ShowCommentsAsync(TodoItem card) => await dialogs.ShowAsync<CommentsDialog>(
        new CommentsContent(Project, card.Id, card.Text, card.Notes),
        "Comments",
        "40rem");

    private async Task AddCardAsync(BoardColumn column)
    {
        if (await dialogs.ShowAsync<TodoEditor>(new TodoEditorContent(Project.Id, null, Project.Users, column.Id), "New todo"))
        {
            toasts.ShowSuccess("The todo was added.");
            await LoadAsync();
        }
    }

    private async Task EditCardAsync(TodoItem card)
    {
        if (await dialogs.ShowAsync<TodoEditor>(new TodoEditorContent(Project.Id, card, Project.Users), "Edit todo"))
        {
            toasts.ShowSuccess("The todo was saved.");
            await LoadAsync();
        }
    }

    private async Task DeleteCardAsync(TodoItem card)
    {
        var confirmed = await dialogs.ConfirmAsync(
            "Delete this todo?",
            $"“{card.Text}” is deleted for everyone. This cannot be undone.",
            "Delete todo",
            cancellationToken => todosClient.DeleteAsync(card.Id, card.Version, cancellationToken));

        if (confirmed)
        {
            toasts.ShowSuccess("The todo was deleted.");
            await LoadAsync();
        }
    }

    private async Task AddColumnAsync()
    {
        if (await dialogs.ShowAsync<ColumnEditor>(new ColumnEditorContent(Project.Id, null), "New column"))
        {
            await LoadAsync();
        }
    }

    private async Task EditColumnAsync(BoardColumn column)
    {
        if (await dialogs.ShowAsync<ColumnEditor>(new ColumnEditorContent(Project.Id, column), "Edit column"))
        {
            await LoadAsync();
        }
    }

    private async Task DeleteColumnAsync(BoardColumn column)
    {
        if (_state.Data is not { } board)
        {
            return;
        }

        var content = new DeleteColumnContent(Project.Id, column, Targets(board, column));

        if (await dialogs.ShowAsync<DeleteColumnDialog>(content, "Delete column"))
        {
            toasts.ShowSuccess($"{column.Name} was deleted.");
            await LoadAsync();
        }
    }

    private async Task ShiftColumnAsync(BoardColumn column, int offset)
    {
        if (_state.Data is not { } before || before.MoveColumn(column.Id, offset) is not { } order)
        {
            return;
        }

        _state = LoadState.Ready(new Board([.. order.Select(id => before.Columns.Single(c => c.Id == id))]));
        _announcement = $"{column.Name} moved to position {order.IndexOf(column.Id) + 1} of {order.Count}.";

        var result = await boardsClient.ReorderColumnsAsync(Project.Id, order, Disposed);

        if (!result.IsSuccess)
        {
            _state = LoadState.Ready(before);
            toasts.ShowError(result.Error.Message);
        }

        // The columns that changed places have new versions.
        await LoadAsync();
    }

    private Task OnEventAsync(ProjectEvent projectEvent) => RefreshAsync();

    private Task RefreshAsync() => InvokeAsync(async () =>
    {
        var version = ++_refreshVersion;

        do
        {
            await Task.Delay(_refreshDelay, Disposed);
        }
        // The answer to a move would be overwritten by a board read before it.
        while (_pendingMoves > 0);

        if (version == _refreshVersion)
        {
            await LoadAsync();
            StateHasChanged();
        }
    });

    public async ValueTask DisposeAsync()
    {
        Dispose();

        Listen(null);

        try
        {
            if (_dragging is not null)
            {
                await _dragging.InvokeVoidAsync("dispose");
                await _dragging.DisposeAsync();
            }

            if (_module is not null)
            {
                await _module.DisposeAsync();
            }
        }
        catch (JSDisconnectedException)
        {
            // The page is gone, and its listeners with it.
        }

        _reference?.Dispose();
    }
}
