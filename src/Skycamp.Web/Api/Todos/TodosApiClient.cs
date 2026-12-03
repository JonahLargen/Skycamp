using Microsoft.AspNetCore.WebUtilities;
using System.Globalization;

namespace Skycamp.Web.Api.Todos;

public sealed class TodosApiClient(HttpClient httpClient) : ApiClient(httpClient)
{
    private const int MaxSearchLength = 100;
    private const int MaxLimit = 100;

    public Task<ApiResult<TodoPage>> ListAsync(Guid projectId, TodoQuery query, string? cursor = null, CancellationToken cancellationToken = default)
    {
        var url = QueryHelpers.AddQueryString($"/todomanagement/projects/{projectId}/todos/v1", new Dictionary<string, string?>
        {
            ["status"] = query.Status.ToString(),
            ["sort"] = query.Sort.ToString(),
            ["order"] = query.Descending ? "Desc" : "Asc",
            ["assigneeId"] = query.AssigneeId,
            ["search"] = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim(),
            ["limit"] = query.Limit.ToString(CultureInfo.InvariantCulture),
            ["cursor"] = cursor
        });

        return GetAsync<TodoPage>(url, cancellationToken);
    }

    // Ordered by due date.
    public Task<ApiResult<List<MyTodo>>> ListMineAsync(Guid workspaceId, DateOnly dueTo, CancellationToken cancellationToken = default)
    {
        var url = QueryHelpers.AddQueryString($"/todomanagement/workspaces/{workspaceId}/my-todos/v1", new Dictionary<string, string?>
        {
            ["status"] = nameof(TodoStatus.Open),
            ["dueTo"] = dueTo.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["limit"] = MaxLimit.ToString(CultureInfo.InvariantCulture)
        });

        return GetAllAsync<MyTodoPage, MyTodo>(url, page => (page.Todos, page.NextCursor), cancellationToken);
    }

    // The API has no endpoint for a single todo. Its text finds it in one request unless that is what changed.
    public async Task<ApiResult<TodoItem>> FindAsync(Guid projectId, Guid todoId, string lastKnownText, CancellationToken cancellationToken = default)
    {
        var search = lastKnownText.Length > MaxSearchLength ? lastKnownText[..MaxSearchLength] : lastKnownText;
        var result = await FindAsync(projectId, todoId, new TodoQuery { Search = search, Limit = MaxLimit }, cancellationToken);

        return result.Error?.Kind == ApiErrorKind.NotFound
            ? await FindAsync(projectId, todoId, new TodoQuery { Limit = MaxLimit }, cancellationToken)
            : result;
    }

    public Task<ApiResult<CreatedResponse>> CreateAsync(Guid projectId, TodoRequest request, CancellationToken cancellationToken = default) =>
        CreateAsync<CreatedResponse>($"/todomanagement/projects/{projectId}/todos/v1", request, cancellationToken);

    public Task<ApiResult> UpdateAsync(Guid todoId, string version, TodoRequest request, CancellationToken cancellationToken = default) =>
        ChangeAsync(HttpMethod.Put, $"/todomanagement/todos/{todoId}/v1", version, request, cancellationToken);

    public Task<ApiResult> DeleteAsync(Guid todoId, string version, CancellationToken cancellationToken = default) =>
        ChangeAsync(HttpMethod.Delete, $"/todomanagement/todos/{todoId}/v1", version, null, cancellationToken);

    public Task<ApiResult<ToggleTodoResponse>> ToggleCompleteAsync(Guid todoId, string version, CancellationToken cancellationToken = default) =>
        ChangeAsync<ToggleTodoResponse>(HttpMethod.Post, $"/todomanagement/todos/{todoId}/toggle-complete/v1", version, null, cancellationToken);

    private async Task<ApiResult<TodoItem>> FindAsync(Guid projectId, Guid todoId, TodoQuery query, CancellationToken cancellationToken)
    {
        string? cursor = null;

        do
        {
            var page = await ListAsync(projectId, query, cursor, cancellationToken);

            if (!page.IsSuccess)
            {
                return page.Error;
            }

            if (page.Data.Todos.FirstOrDefault(todo => todo.Id == todoId) is { } found)
            {
                return found;
            }

            cursor = page.Data.NextCursor;
        }
        while (cursor is not null);

        return new ApiError(ApiErrorKind.NotFound, "The todo no longer exists.");
    }
}
