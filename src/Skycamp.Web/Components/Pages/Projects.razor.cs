using Microsoft.AspNetCore.Components;
using Microsoft.FluentUI.AspNetCore.Components;
using Skycamp.Web.Api;
using Skycamp.Web.Api.Projects;
using Skycamp.Web.Components.Common;
using Skycamp.Web.Components.Forms;
using Skycamp.Web.Components.Projects;
using Skycamp.Web.Services;

namespace Skycamp.Web.Components.Pages;

public sealed partial class Projects(
    ProjectsApiClient projectsClient,
    WorkspaceContext workspaces,
    NavigationManager navigation,
    IDialogService dialogs,
    IToastService toasts)
{
    private const int PageSize = 24;

    private static readonly TimeSpan _searchDelay = TimeSpan.FromMilliseconds(300);

    private LoadState<List<ProjectItem>> _state = LoadState.Loading<List<ProjectItem>>();
    private (Guid? WorkspaceId, ProjectQuery? Query) _loaded;
    private string? _search;
    private string? _appliedSearch;
    private int _searchVersion;
    private int _visible = PageSize;

    [SupplyParameterFromQuery(Name = "q")]
    private string? SearchParameter { get; set; }

    [SupplyParameterFromQuery(Name = "show")]
    private string? ShowParameter { get; set; }

    [SupplyParameterFromQuery(Name = "sort")]
    private string? SortParameter { get; set; }

    [PersistentState]
    public List<ProjectItem>? Prerendered { get; set; }

    private WorkspaceContext Workspaces => workspaces;

    private string ShowValue => ShowParameter is "favorites" or "archived" or "all" ? ShowParameter : "active";

    private string SortValue => Query.Sort.ToString().ToLowerInvariant();

    private bool IsFiltered => !string.IsNullOrWhiteSpace(SearchParameter) || ShowValue != "active";

    private string? Summary => _state.Data is { } projects ? $"{projects.Count} {(projects.Count == 1 ? "project" : "projects")}" : null;

    private ProjectQuery Query => new()
    {
        Search = SearchParameter,
        FavoritesOnly = ShowValue == "favorites",
        Status = ShowValue switch
        {
            "archived" => ProjectStatus.Archived,
            "all" => ProjectStatus.All,
            _ => ProjectStatus.Active
        },
        Sort = Enum.TryParse<ProjectSort>(SortParameter, ignoreCase: true, out var sort) && Enum.IsDefined(sort) ? sort : ProjectSort.Default
    };

    protected override void OnInitialized() => workspaces.Changed += OnWorkspaceChanged;

    protected override async Task OnParametersSetAsync()
    {
        // What is being typed is ahead of the address, so only an address that came from elsewhere replaces it.
        if (SearchParameter != _appliedSearch)
        {
            _appliedSearch = SearchParameter;
            _search = SearchParameter;
        }

        await workspaces.EnsureLoadedAsync();
        await LoadIfNeededAsync();
    }

    private void OnWorkspaceChanged() => _ = InvokeAsync(async () =>
    {
        await LoadIfNeededAsync();
        StateHasChanged();
    });

    private async Task LoadIfNeededAsync()
    {
        if (_loaded == (workspaces.Current?.Id, Query))
        {
            return;
        }

        if (Prerendered is { } prerendered)
        {
            Prerendered = null;
            _loaded = (workspaces.Current?.Id, Query);
            _state = LoadState.Ready(prerendered);
            return;
        }

        await LoadAsync();

        if (!RendererInfo.IsInteractive)
        {
            Prerendered = _state.Data;
        }
    }

    private async Task LoadAsync()
    {
        if (workspaces.Error is not null && workspaces.Workspaces is null)
        {
            await workspaces.ReloadAsync();
        }

        if (workspaces.Current is not { } workspace)
        {
            _state = workspaces.Error is { } error ? LoadState.Failed<List<ProjectItem>>(error) : _state;
            return;
        }

        var target = (workspace.Id, Query);

        // Filtering keeps the old results on screen until the new ones are there.
        if (_loaded.WorkspaceId != workspace.Id || _state.Data is null)
        {
            _state = LoadState.Loading<List<ProjectItem>>();
        }

        _loaded = target;
        _visible = PageSize;

        var result = await projectsClient.ListAsync(workspace.Id, target.Query, Disposed);

        // A later change of the filters has started its own request.
        if (_loaded == target)
        {
            _state = LoadState.From(result);
        }
    }

    private async Task OnSearchAsync()
    {
        var version = ++_searchVersion;

        await Task.Delay(_searchDelay, Disposed);

        if (version == _searchVersion)
        {
            _appliedSearch = string.IsNullOrWhiteSpace(_search) ? null : _search;
            SetQuery("q", _appliedSearch);
        }
    }

    private void OnShowChanged(ChangeEventArgs e) => SetQuery("show", e.Value?.ToString() is "active" ? null : e.Value?.ToString());

    private void OnSortChanged(ChangeEventArgs e) => SetQuery("sort", e.Value?.ToString() is "default" ? null : e.Value?.ToString());

    private void SetQuery(string name, string? value) =>
        navigation.NavigateTo(navigation.GetUriWithQueryParameter(name, value), replace: true);

    private async Task ToggleFavoriteAsync(ProjectItem project)
    {
        Replace(project with { IsFavorite = !project.IsFavorite });

        var result = await projectsClient.ToggleFavoriteAsync(workspaces.Current!.Id, project.Id, Disposed);

        if (!result.IsSuccess)
        {
            Replace(project);
            toasts.ShowError(result.Error.Message);
        }
    }

    private void Replace(ProjectItem project)
    {
        if (_state.Data is { } projects)
        {
            _state = LoadState.Ready<List<ProjectItem>>([.. projects.Select(p => p.Id == project.Id ? project : p)]);
        }
    }

    private async Task CreateAsync()
    {
        var content = ProjectEditorContent.New(workspaces.Current!.Id);

        if (await dialogs.ShowAsync<ProjectEditor>(content, "New project"))
        {
            toasts.ShowSuccess($"{content.Form.Name} was created.");
            await LoadAsync();
        }
    }

    private async Task BrowseAsync()
    {
        if (await dialogs.ShowAsync<JoinProjectDialog>(new JoinProjectContent(workspaces.Current!.Id), "Open projects", "36rem"))
        {
            await LoadAsync();
        }
    }

    private async Task EditAsync(ProjectItem project)
    {
        if (await dialogs.ShowAsync<ProjectEditor>(ProjectEditorContent.Edit(workspaces.Current!.Id, project), "Edit project"))
        {
            toasts.ShowSuccess("The project was saved.");
            await LoadAsync();
        }
    }

    private async Task ArchiveAsync(ProjectItem project) =>
        await ApplyAsync(projectsClient.ArchiveAsync(workspaces.Current!.Id, project.Id, Disposed), $"{project.Name} was archived.");

    private async Task UnarchiveAsync(ProjectItem project) =>
        await ApplyAsync(projectsClient.UnarchiveAsync(workspaces.Current!.Id, project.Id, Disposed), $"{project.Name} was restored.");

    private async Task DeleteAsync(ProjectItem project)
    {
        var confirmed = await dialogs.ConfirmAsync(
            $"Delete {project.Name}?",
            "Its todos and activity are deleted too. This cannot be undone.",
            "Delete project",
            cancellationToken => projectsClient.DeleteAsync(workspaces.Current!.Id, project.Id, project.Version, cancellationToken));

        if (confirmed)
        {
            toasts.ShowSuccess($"{project.Name} was deleted.");
            await LoadAsync();
        }
    }

    private async Task ApplyAsync(Task<ApiResult> change, string success)
    {
        var result = await change;

        if (result.IsSuccess)
        {
            toasts.ShowSuccess(success);
        }
        else
        {
            toasts.ShowError(result.Error.Message);
        }

        await LoadAsync();
    }

    protected override void Dispose(bool disposing)
    {
        workspaces.Changed -= OnWorkspaceChanged;
        base.Dispose(disposing);
    }
}
