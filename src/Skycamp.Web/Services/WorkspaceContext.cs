using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Skycamp.Web.Api;
using Skycamp.Web.Api.Workspaces;

namespace Skycamp.Web.Services;

// The workspaces of the signed-in user and which of them the pages show. One per circuit.
public sealed class WorkspaceContext(WorkspacesApiClient apiClient, BrowserState browser, IJSRuntime jsRuntime)
{
    private Task? _loading;

    // Not raised by the first load, which everyone who needs the list awaits.
    public event Action? Changed;

    [PersistentState]
    public List<WorkspaceItem>? Workspaces { get; set; }

    public ApiError? Error { get; private set; }

    public WorkspaceItem? Current =>
        Workspaces?.FirstOrDefault(w => w.Id == browser.WorkspaceId) ?? Workspaces?.FirstOrDefault();

    // The shell and the page ask for the same list while they render.
    public Task EnsureLoadedAsync()
    {
        if (Workspaces is not null)
        {
            return Task.CompletedTask;
        }

        if (_loading is null or { IsCompleted: true })
        {
            _loading = LoadAsync();
        }

        return _loading;
    }

    public async Task ReloadAsync()
    {
        await LoadAsync();

        Changed?.Invoke();
    }

    // Shows a workspace without remembering it for the next visit, which is possible while prerendering too.
    public void Show(Guid workspaceId)
    {
        if (Current?.Id == workspaceId)
        {
            return;
        }

        browser.WorkspaceId = workspaceId;
        Changed?.Invoke();
    }

    public async Task SelectAsync(Guid workspaceId)
    {
        Show(workspaceId);
        await jsRuntime.InvokeVoidAsync("skycamp.rememberWorkspace", workspaceId);
    }

    private async Task LoadAsync()
    {
        var result = await apiClient.ListAsync();

        if (result.IsSuccess)
        {
            Workspaces = [.. result.Data.OrderBy(w => w.Name, StringComparer.CurrentCultureIgnoreCase)];
        }

        Error = result.Error;
    }
}
