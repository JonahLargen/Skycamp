namespace Skycamp.Web.Api.Boards;

public sealed class BoardsApiClient(HttpClient httpClient) : ApiClient(httpClient)
{
    public Task<ApiResult<Board>> GetAsync(Guid projectId, CancellationToken cancellationToken = default) =>
        GetAsync<Board>($"{Url(projectId)}/v1", cancellationToken);

    public Task<ApiResult<MoveTodoResponse>> MoveAsync(Guid todoId, string version, MoveTodoRequest request, CancellationToken cancellationToken = default) =>
        ChangeAsync<MoveTodoResponse>(HttpMethod.Post, $"/todomanagement/todos/{todoId}/move/v1", version, request, cancellationToken);

    public Task<ApiResult<CreatedResponse>> CreateColumnAsync(Guid projectId, BoardColumnRequest request, CancellationToken cancellationToken = default) =>
        CreateAsync<CreatedResponse>($"{Url(projectId)}/columns/v1", request, cancellationToken);

    public Task<ApiResult> UpdateColumnAsync(Guid projectId, Guid columnId, string version, BoardColumnRequest request, CancellationToken cancellationToken = default) =>
        ChangeAsync(HttpMethod.Put, $"{Url(projectId)}/columns/{columnId}/v1", version, request, cancellationToken);

    public Task<ApiResult> DeleteColumnAsync(Guid projectId, Guid columnId, string version, Guid targetColumnId, CancellationToken cancellationToken = default) =>
        ChangeAsync(HttpMethod.Delete, $"{Url(projectId)}/columns/{columnId}/v1?targetColumnId={targetColumnId}", version, null, cancellationToken);

    public Task<ApiResult> ReorderColumnsAsync(Guid projectId, IReadOnlyList<Guid> columnIds, CancellationToken cancellationToken = default) =>
        PutAsync($"{Url(projectId)}/column-order/v1", new ColumnOrderRequest(columnIds), cancellationToken);

    private static string Url(Guid projectId) => $"/todomanagement/projects/{projectId}/board";
}
