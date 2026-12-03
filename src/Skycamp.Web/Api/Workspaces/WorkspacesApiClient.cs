namespace Skycamp.Web.Api.Workspaces;

public sealed class WorkspacesApiClient(HttpClient httpClient) : ApiClient(httpClient)
{
    private const string Url = "/projectmanagement/workspaces";

    public async Task<ApiResult<List<WorkspaceItem>>> ListAsync(CancellationToken cancellationToken = default)
    {
        var result = await GetAsync<WorkspacesResponse>($"{Url}/v1", cancellationToken);

        return result.IsSuccess ? result.Data.Workspaces : result.Error;
    }

    public Task<ApiResult<CreatedResponse>> CreateAsync(WorkspaceRequest request, CancellationToken cancellationToken = default) =>
        CreateAsync<CreatedResponse>($"{Url}/v1", request, cancellationToken);

    public Task<ApiResult> UpdateAsync(Guid workspaceId, string version, WorkspaceRequest request, CancellationToken cancellationToken = default) =>
        ChangeAsync(HttpMethod.Put, $"{Url}/{workspaceId}/v1", version, request, cancellationToken);

    public Task<ApiResult> DeleteAsync(Guid workspaceId, string version, CancellationToken cancellationToken = default) =>
        ChangeAsync(HttpMethod.Delete, $"{Url}/{workspaceId}/v1", version, null, cancellationToken);

    private sealed record WorkspacesResponse(List<WorkspaceItem> Workspaces);
}
