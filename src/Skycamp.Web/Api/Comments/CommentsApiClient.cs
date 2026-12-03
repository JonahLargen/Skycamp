namespace Skycamp.Web.Api.Comments;

public sealed class CommentsApiClient(HttpClient httpClient) : ApiClient(httpClient)
{
    private const int PageSize = 100;

    // Oldest first.
    public async Task<ApiResult<List<CommentItem>>> ListAsync(Guid todoId, CancellationToken cancellationToken = default)
    {
        var comments = new List<CommentItem>();
        string? cursor = null;

        do
        {
            var query = cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}";
            var page = await GetAsync<CommentPage>($"/todomanagement/todos/{todoId}/comments/v1?limit={PageSize}{query}", cancellationToken);

            if (!page.IsSuccess)
            {
                return page.Error;
            }

            comments.AddRange(page.Data.Comments);
            cursor = page.Data.NextCursor;
        }
        while (cursor is not null);

        return comments;
    }

    public Task<ApiResult<CreatedResponse>> CreateAsync(Guid todoId, string body, CancellationToken cancellationToken = default) =>
        CreateAsync<CreatedResponse>($"/todomanagement/todos/{todoId}/comments/v1", new CommentRequest(body), cancellationToken);

    public Task<ApiResult> UpdateAsync(Guid commentId, string version, string body, CancellationToken cancellationToken = default) =>
        ChangeAsync(HttpMethod.Put, $"/todomanagement/comments/{commentId}/v1", version, new CommentRequest(body), cancellationToken);

    public Task<ApiResult> DeleteAsync(Guid commentId, string version, CancellationToken cancellationToken = default) =>
        ChangeAsync(HttpMethod.Delete, $"/todomanagement/comments/{commentId}/v1", version, null, cancellationToken);
}
