using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.FluentUI.AspNetCore.Components;
using Skycamp.Contracts.Events;
using Skycamp.Web.Api;
using Skycamp.Web.Api.Projects;
using Skycamp.Web.Components.Common;
using Skycamp.Web.Components.Forms;
using Skycamp.Web.Components.Projects;
using Skycamp.Web.Services;

namespace Skycamp.Web.Components.Pages;

public sealed partial class ProjectPage(
    ProjectsApiClient projectsClient,
    WorkspaceContext workspaces,
    FeedConnectionFactory connections,
    NavigationManager navigation,
    IDialogService dialogs,
    IToastService toasts)
{
    private LoadState<ProjectDetails> _state = LoadState.Loading<ProjectDetails>();
    private Guid _loadedId;
    private Guid _workspaceId;
    private FeedConnection? _feed;
    private Guid _feedProjectId;
    private FeedStatus _feedStatus;

    [Parameter]
    public Guid ProjectId { get; set; }

    [PersistentState]
    public ProjectDetails? Prerendered { get; set; }

    private string Tab => navigation.ToAbsoluteUri(navigation.Uri).AbsolutePath.TrimEnd('/').Split('/')[^1];

    protected override void OnInitialized()
    {
        workspaces.Changed += OnWorkspaceChanged;
        // Switching tabs leaves the parameters unchanged, and then nothing renders this page again.
        navigation.LocationChanged += OnLocationChanged;
    }

    protected override async Task OnParametersSetAsync()
    {
        if (_loadedId == ProjectId)
        {
            return;
        }

        _loadedId = ProjectId;
        await workspaces.EnsureLoadedAsync();

        if (Prerendered is { } prerendered && workspaces.Current is { } workspace)
        {
            Prerendered = null;
            _workspaceId = workspace.Id;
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
        if (_state.Data is null || _feedProjectId == _state.Data.Id)
        {
            return;
        }

        _feedProjectId = _state.Data.Id;

        if (_feed is not null)
        {
            await _feed.DisposeAsync();
        }

        _feed = connections.Create();
        _feed.Received += OnEventAsync;
        _feed.StatusChanged += status => InvokeAsync(() =>
        {
            _feedStatus = status;
            StateHasChanged();
        });
        _feed.Resumed += () => InvokeAsync(LoadMissedAsync);
        StateHasChanged();

        await _feed.StartAsync(FeedScope.Project(_feedProjectId), Disposed);
    }

    private Task OnEventAsync(ProjectEvent projectEvent) => InvokeAsync(() =>
    {
        if (projectEvent is ProjectDeletedEventV1 && projectEvent.ProjectId == ProjectId)
        {
            toasts.ShowInfo($"{projectEvent.ProjectName} was deleted by {projectEvent.ActorDisplayName ?? "someone"}.");
            navigation.NavigateTo("/projects");
        }
    });

    // The project may have been changed or deleted while the hub was away.
    private async Task LoadMissedAsync()
    {
        var result = await projectsClient.GetAsync(_workspaceId, ProjectId, Disposed);

        if (result.IsSuccess)
        {
            _state = LoadState.Ready(result.Data);
        }
        else if (result.Error.Kind == ApiErrorKind.NotFound)
        {
            toasts.ShowInfo($"{_state.Data?.Name} no longer exists, or you no longer have access to it.");
            navigation.NavigateTo("/projects");
            return;
        }

        StateHasChanged();
    }

    private async Task LoadAsync()
    {
        _state = LoadState.Loading<ProjectDetails>();

        var projectId = ProjectId;
        var result = await FindAsync(projectId);

        if (projectId != ProjectId)
        {
            return;
        }

        if (result.Error?.Kind == ApiErrorKind.NotFound)
        {
            navigation.NotFound();
            return;
        }

        _state = LoadState.From(result);
    }

    // Links to a project do not name its workspace, and it may be another one than the user last worked in.
    private async Task<ApiResult<ProjectDetails>> FindAsync(Guid projectId)
    {
        if (workspaces.Workspaces is null)
        {
            await workspaces.ReloadAsync();
        }

        if (workspaces.Workspaces is null)
        {
            return workspaces.Error!;
        }

        ApiResult<ProjectDetails> result = new ApiError(ApiErrorKind.NotFound, "Project does not exist.");

        foreach (var workspace in workspaces.Workspaces.OrderByDescending(w => w.Id == workspaces.Current?.Id))
        {
            result = await projectsClient.GetAsync(workspace.Id, projectId, Disposed);

            if (result.Error?.Kind != ApiErrorKind.NotFound)
            {
                _workspaceId = workspace.Id;
                workspaces.Show(workspace.Id);
                break;
            }
        }

        return result;
    }

    // Keeps the page on screen while the project is fetched again.
    private async Task ReloadAsync()
    {
        var result = await projectsClient.GetAsync(_workspaceId, ProjectId, Disposed);

        if (result.IsSuccess)
        {
            _state = LoadState.Ready(result.Data);
        }
        else
        {
            toasts.ShowError(result.Error.Message);
        }
    }

    private Task EditAsync() => ShowEditorAsync<ProjectEditor>(ProjectEditorContent.Edit(_workspaceId, _state.Data!), "Edit project");

    private Task EditProgressAsync() => ShowEditorAsync<ProjectProgressEditor>(new ProjectProgressContent(_workspaceId, _state.Data!), "Project progress");

    private Task EditDatesAsync() => ShowEditorAsync<ProjectScheduleEditor>(new ProjectScheduleContent(_workspaceId, _state.Data!), "Project dates");

    private async Task ShowEditorAsync<TEditor>(object content, string title)
        where TEditor : IDialogContentComponent
    {
        if (await dialogs.ShowAsync<TEditor>(content, title))
        {
            toasts.ShowSuccess("The project was saved.");
            await ReloadAsync();
        }
    }

    private void OnLocationChanged(object? sender, LocationChangedEventArgs e) => InvokeAsync(StateHasChanged);

    private void OnWorkspaceChanged()
    {
        if (_state.Data is not null && workspaces.Current?.Id is { } current && current != _workspaceId)
        {
            _ = InvokeAsync(() => navigation.NavigateTo("/projects"));
        }
    }

    public async ValueTask DisposeAsync()
    {
        workspaces.Changed -= OnWorkspaceChanged;
        navigation.LocationChanged -= OnLocationChanged;
        Dispose();

        if (_feed is not null)
        {
            await _feed.DisposeAsync();
        }
    }
}
