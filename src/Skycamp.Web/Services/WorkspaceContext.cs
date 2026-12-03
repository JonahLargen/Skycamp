using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Skycamp.Web.Api;

namespace Skycamp.Web.Services;

// The workspaces of the signed-in user and which of them the pages show. One per circuit.
public sealed class WorkspaceContext(ApplicationApiClient apiClient, BrowserState browser, IJSRuntime jsRuntime)
{
    private Task? _loading;

    public event Action? Changed;

    [PersistentState]
    public List<GetWorkspacesResponseItem>? Workspaces { get; set; }

    public string? Error { get; private set; }

    public GetWorkspacesResponseItem? Current =>
        Workspaces?.FirstOrDefault(w => w.Id == browser.WorkspaceId) ?? Workspaces?.FirstOrDefault();

    // The shell and the page ask for the same list while they render.
    public Task EnsureLoadedAsync() => Workspaces is not null ? Task.CompletedTask : _loading ??= ReloadAsync();

    public async Task ReloadAsync()
    {
        try
        {
            var result = await apiClient.GetWorkspacesAsync();

            if (result.IsSuccess)
            {
                Workspaces = [.. result.Data.Workspaces.OrderBy(w => w.Name, StringComparer.CurrentCultureIgnoreCase)];
            }

            Error = result.ErrorMessage;
        }
        finally
        {
            _loading = null;
        }

        Changed?.Invoke();
    }

    public async Task SelectAsync(Guid workspaceId)
    {
        browser.WorkspaceId = workspaceId;
        await jsRuntime.InvokeVoidAsync("skycamp.rememberWorkspace", workspaceId);

        Changed?.Invoke();
    }
}
