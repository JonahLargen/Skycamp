using Skycamp.Web.Models;

namespace Skycamp.Web.Services;

public sealed class WorkspaceStateService(WorkspaceContext workspaces)
{
    public async Task<WorkspaceState?> GetSelectedWorkspaceAsync()
    {
        await workspaces.EnsureLoadedAsync();

        return workspaces.Current is { } workspace
            ? new WorkspaceState { WorkspaceId = workspace.Id, WorkspaceName = workspace.Name }
            : null;
    }

    public Task SetSelectedWorkspaceAsync(WorkspaceState workspace) => workspaces.SelectAsync(workspace.WorkspaceId);

    public Task RemoveSelectedWorkspaceAsync() => workspaces.ReloadAsync();
}
