namespace Skycamp.Web.Api.Comments;

public sealed class CommentsApiClient(HttpClient httpClient) : ApiClient(httpClient)
{
    // Oldest first.
    public Task<ApiResult<List<CommentItem>>> ListAsync(Guid todoId, CancellationToken cancellationToken = default) =>
        GetAllAsync<CommentPage, CommentItem>(
            $"/todomanagement/todos/{todoId}/comments/v1?limit=100",
            page => (page.Comments, page.NextCursor),
            cancellationToken);

    public Task<ApiResult<CreatedResponse>> CreateAsync(Guid todoId, string body, CancellationToken cancellationToken = default) =>
        CreateAsync<CreatedResponse>($"/todomanagement/todos/{todoId}/comments/v1", new CommentRequest(body), cancellationToken);

    public Task<ApiResult> UpdateAsync(Guid commentId, string version, string body, CancellationToken cancellationToken = default) =>
        ChangeAsync(HttpMethod.Put, $"/todomanagement/comments/{commentId}/v1", version, new CommentRequest(body), cancellationToken);

    public Task<ApiResult> DeleteAsync(Guid commentId, string version, CancellationToken cancellationToken = default) =>
        ChangeAsync(HttpMethod.Delete, $"/todomanagement/comments/{commentId}/v1", version, null, cancellationToken);
}
