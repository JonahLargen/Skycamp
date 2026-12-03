namespace Skycamp.Web.Api.Workspaces;

public sealed class WorkspacesApiClient(HttpClient httpClient) : ApiClient(httpClient)
{
    private const string Url = "/projectmanagement/workspaces";

    public Task<ApiResult<List<WorkspaceItem>>> ListAsync(CancellationToken cancellationToken = default) =>
        GetAllAsync<WorkspacesResponse, WorkspaceItem>($"{Url}/v1", page => (page.Workspaces, page.NextCursor), cancellationToken);

    public Task<ApiResult<CreatedResponse>> CreateAsync(WorkspaceRequest request, CancellationToken cancellationToken = default) =>
        CreateAsync<CreatedResponse>($"{Url}/v1", request, cancellationToken);

    public Task<ApiResult> UpdateAsync(Guid workspaceId, string version, WorkspaceRequest request, CancellationToken cancellationToken = default) =>
        ChangeAsync(HttpMethod.Put, $"{Url}/{workspaceId}/v1", version, request, cancellationToken);

    public Task<ApiResult> DeleteAsync(Guid workspaceId, string version, CancellationToken cancellationToken = default) =>
        ChangeAsync(HttpMethod.Delete, $"{Url}/{workspaceId}/v1", version, null, cancellationToken);

    private sealed record WorkspacesResponse(List<WorkspaceItem> Workspaces, string? NextCursor);
}
