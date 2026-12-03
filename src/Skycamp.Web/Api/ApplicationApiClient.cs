using System.Net.Http.Headers;
using System.Text.Json.Serialization;

namespace Skycamp.Web.Api;

public class ApplicationApiClient(HttpClient httpClient) : BaseApiClient
{
    public async Task<ApiDataResult<CreateWorkspaceResponse>> CreateWorkspaceAsync(CreateWorkspaceRequest request, CancellationToken cancellationToken = default)
    {
        var response = await CreateAsync("/projectmanagement/workspaces/v1", request, cancellationToken);

        return await CreateApiDataResultAsync<CreateWorkspaceResponse>(response);
    }

    public async Task<ApiResult> EditWorkspaceAsync(Guid workspaceId, string version, EditWorkspaceRequest request, CancellationToken cancellationToken = default)
    {
        var response = await ChangeAsync(HttpMethod.Put, $"/projectmanagement/workspaces/{workspaceId}/v1", version, request, cancellationToken);

        return await CreateApiResultAsync(response);
    }

    public async Task<ApiResult> DeleteWorkspaceAsync(Guid workspaceId, string version, CancellationToken cancellationToken = default)
    {
        var response = await ChangeAsync(HttpMethod.Delete, $"/projectmanagement/workspaces/{workspaceId}/v1", version, null, cancellationToken);

        return await CreateApiResultAsync(response);
    }

    public async Task<ApiDataResult<CreateProjectResponse>> CreateProjectAsync(Guid workspaceId, CreateProjectRequest request, CancellationToken cancellationToken = default)
    {
        var response = await CreateAsync($"/projectmanagement/workspaces/{workspaceId}/projects/v1", request, cancellationToken);

        return await CreateApiDataResultAsync<CreateProjectResponse>(response);
    }

    public async Task<ApiResult> EditProjectAsync(Guid workspaceId, Guid projectId, string version, EditProjectRequest request, CancellationToken cancellationToken = default)
    {
        var response = await ChangeAsync(HttpMethod.Put, $"/projectmanagement/workspaces/{workspaceId}/projects/{projectId}/v1", version, request, cancellationToken);

        return await CreateApiResultAsync(response);
    }

    public async Task<ApiResult> EditProjectDatesAsync(Guid workspaceId, Guid projectId, string version, EditProjectDatesRequest request, CancellationToken cancellationToken = default)
    {
        var response = await ChangeAsync(HttpMethod.Post, $"/projectmanagement/workspaces/{workspaceId}/projects/{projectId}/updatedates/v1", version, request, cancellationToken);

        return await CreateApiResultAsync(response);
    }

    public async Task<ApiResult> EditProjectProgressAsync(Guid workspaceId, Guid projectId, string version, EditProjectProgressRequest request, CancellationToken cancellationToken = default)
    {
        var response = await ChangeAsync(HttpMethod.Post, $"/projectmanagement/workspaces/{workspaceId}/projects/{projectId}/updateprogress/v1", version, request, cancellationToken);

        return await CreateApiResultAsync(response);
    }

    public async Task<ApiResult> DeleteProjectAsync(Guid workspaceId, Guid projectId, string version, CancellationToken cancellationToken = default)
    {
        var response = await ChangeAsync(HttpMethod.Delete, $"/projectmanagement/workspaces/{workspaceId}/projects/{projectId}/v1", version, null, cancellationToken);

        return await CreateApiResultAsync(response);
    }

    public async Task<ApiResult> ArchiveProjectAsync(Guid workspaceId, Guid projectId, CancellationToken cancellationToken = default)
    {
        var response = await httpClient.PostAsync($"/projectmanagement/workspaces/{workspaceId}/projects/{projectId}/archive/v1", null, cancellationToken);

        return await CreateApiResultAsync(response);
    }

    public async Task<ApiResult> UnarchiveProjectAsync(Guid workspaceId, Guid projectId, CancellationToken cancellationToken = default)
    {
        var response = await httpClient.PostAsync($"/projectmanagement/workspaces/{workspaceId}/projects/{projectId}/unarchive/v1", null, cancellationToken);

        return await CreateApiResultAsync(response);
    }

    public async Task<ApiResult> ToggleProjectFavoriteAsync(Guid workspaceId, Guid projectId, CancellationToken cancellationToken = default)
    {
        var response = await httpClient.PostAsync($"/projectmanagement/workspaces/{workspaceId}/projects/{projectId}/toggle-favorite/v1", null, cancellationToken);

        return await CreateApiResultAsync(response);
    }

    public async Task<ApiDataResult<GetWorkspacesResponse>> GetWorkspacesAsync(CancellationToken cancellationToken = default)
    {
        var response = await httpClient.GetAsync("/projectmanagement/workspaces/v1", cancellationToken);

        return await CreateApiDataResultAsync<GetWorkspacesResponse>(response);
    }

    public async Task<ApiDataResult<GetProjectsByWorkspaceIdResponse>> GetProjectsByWorkspaceIdAsync(Guid workspaceId, CancellationToken cancellationToken = default)
    {
        var response = await httpClient.GetAsync($"/projectmanagement/workspaces/{workspaceId}/projects/v1", cancellationToken);

        return await CreateApiDataResultAsync<GetProjectsByWorkspaceIdResponse>(response);
    }

    public async Task<ApiDataResult<GetProjectByIdResponse>> GetProjectByIdAsync(Guid workspaceId, Guid projectId, CancellationToken cancellationToken = default)
    {
        var response = await httpClient.GetAsync($"/projectmanagement/workspaces/{workspaceId}/projects/{projectId}/v1", cancellationToken);

        return await CreateApiDataResultAsync<GetProjectByIdResponse>(response);
    }

    public async Task<ApiDataResult<GetTodosByProjectResponse>> GetTodosByProjectAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        var todos = new List<GetTodosByProjectResponseItem>();
        string? cursor = null;

        do
        {
            var query = cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}";
            var response = await httpClient.GetAsync($"/todomanagement/projects/{projectId}/todos/v1?limit=100{query}", cancellationToken);
            var page = await CreateApiDataResultAsync<GetTodosByProjectResponse>(response);

            if (!page.IsSuccess)
            {
                return page;
            }

            todos.AddRange(page.Data.Todos);
            cursor = page.Data.NextCursor;
        }
        while (cursor is not null);

        return new ApiDataResult<GetTodosByProjectResponse> { IsSuccess = true, Data = new GetTodosByProjectResponse { Todos = todos } };
    }

    public async Task<ApiDataResult<CreateTodoResponse>> CreateTodoAsync(Guid projectId, CreateTodoRequest request, CancellationToken cancellationToken = default)
    {
        var response = await CreateAsync($"/todomanagement/projects/{projectId}/todos/v1", request, cancellationToken);

        return await CreateApiDataResultAsync<CreateTodoResponse>(response);
    }

    public async Task<ApiResult> UpdateTodoAsync(Guid todoId, string version, UpdateTodoRequest request, CancellationToken cancellationToken = default)
    {
        var response = await ChangeAsync(HttpMethod.Put, $"/todomanagement/todos/{todoId}/v1", version, request, cancellationToken);

        return await CreateApiResultAsync(response);
    }

    public async Task<ApiResult> DeleteTodoAsync(Guid todoId, string version, CancellationToken cancellationToken = default)
    {
        var response = await ChangeAsync(HttpMethod.Delete, $"/todomanagement/todos/{todoId}/v1", version, null, cancellationToken);

        return await CreateApiResultAsync(response);
    }

    public async Task<ApiDataResult<ToggleTodoCompleteResponse>> ToggleTodoCompleteAsync(Guid todoId, string version, CancellationToken cancellationToken = default)
    {
        var response = await ChangeAsync(HttpMethod.Post, $"/todomanagement/todos/{todoId}/toggle-complete/v1", version, null, cancellationToken);

        return await CreateApiDataResultAsync<ToggleTodoCompleteResponse>(response);
    }

    public async Task<ApiDataResult<GetProjectActivitiesResponse>> GetProjectActivitiesAsync(Guid projectId, int? limit = null, CancellationToken cancellationToken = default)
    {
        var url = $"/projectmanagement/projects/{projectId}/activities/v1";
        if (limit.HasValue)
        {
            url += $"?limit={limit.Value}";
        }

        var response = await httpClient.GetAsync(url, cancellationToken);

        return await CreateApiDataResultAsync<GetProjectActivitiesResponse>(response);
    }

    // Workspace User Management
    public async Task<ApiDataResult<GetWorkspaceUsersResponse>> GetWorkspaceUsersAsync(Guid workspaceId, CancellationToken cancellationToken = default)
    {
        var response = await httpClient.GetAsync($"/projectmanagement/workspaces/{workspaceId}/users/v1", cancellationToken);

        return await CreateApiDataResultAsync<GetWorkspaceUsersResponse>(response);
    }

    public async Task<ApiResult> AddWorkspaceUserAsync(Guid workspaceId, AddWorkspaceUserRequest request, CancellationToken cancellationToken = default)
    {
        var response = await httpClient.PostAsJsonAsync($"/projectmanagement/workspaces/{workspaceId}/users/v1", request, cancellationToken);

        return await CreateApiResultAsync(response);
    }

    public async Task<ApiResult> UpdateWorkspaceUserAsync(Guid workspaceId, string userId, UpdateWorkspaceUserRequest request, CancellationToken cancellationToken = default)
    {
        var response = await httpClient.PutAsJsonAsync($"/projectmanagement/workspaces/{workspaceId}/users/{userId}/v1", request, cancellationToken);

        return await CreateApiResultAsync(response);
    }

    public async Task<ApiResult> RemoveWorkspaceUserAsync(Guid workspaceId, string userId, CancellationToken cancellationToken = default)
    {
        var response = await httpClient.DeleteAsync($"/projectmanagement/workspaces/{workspaceId}/users/{userId}/v1", cancellationToken);

        return await CreateApiResultAsync(response);
    }

    // Project User Management
    public async Task<ApiResult> AddProjectUserAsync(Guid workspaceId, Guid projectId, AddProjectUserRequest request, CancellationToken cancellationToken = default)
    {
        var response = await httpClient.PostAsJsonAsync($"/projectmanagement/workspaces/{workspaceId}/projects/{projectId}/users/v1", request, cancellationToken);

        return await CreateApiResultAsync(response);
    }

    public async Task<ApiResult> UpdateProjectUserAsync(Guid workspaceId, Guid projectId, string userId, UpdateProjectUserRequest request, CancellationToken cancellationToken = default)
    {
        var response = await httpClient.PutAsJsonAsync($"/projectmanagement/workspaces/{workspaceId}/projects/{projectId}/users/{userId}/v1", request, cancellationToken);

        return await CreateApiResultAsync(response);
    }

    public async Task<ApiResult> RemoveProjectUserAsync(Guid workspaceId, Guid projectId, string userId, CancellationToken cancellationToken = default)
    {
        var response = await httpClient.DeleteAsync($"/projectmanagement/workspaces/{workspaceId}/projects/{projectId}/users/{userId}/v1", cancellationToken);

        return await CreateApiResultAsync(response);
    }

    // All Access Projects
    public async Task<ApiDataResult<GetAllAccessProjectsResponse>> GetAllAccessProjectsAsync(Guid workspaceId, CancellationToken cancellationToken = default)
    {
        var response = await httpClient.GetAsync($"/projectmanagement/workspaces/{workspaceId}/all-access-projects/v1", cancellationToken);

        return await CreateApiDataResultAsync<GetAllAccessProjectsResponse>(response);
    }

    public async Task<ApiResult> JoinAllAccessProjectAsync(Guid workspaceId, Guid projectId, CancellationToken cancellationToken = default)
    {
        var response = await httpClient.PostAsync($"/projectmanagement/workspaces/{workspaceId}/projects/{projectId}/join/v1", null, cancellationToken);

        return await CreateApiResultAsync(response);
    }

    // The resilience handler resends the same message, so the API recognizes a create that already went through.
    private async Task<HttpResponseMessage> CreateAsync<T>(string url, T body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());

        return await httpClient.SendAsync(request, cancellationToken);
    }

    private async Task<HttpResponseMessage> ChangeAsync(HttpMethod method, string url, string version, object? body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, url);
        request.Headers.IfMatch.Add(new EntityTagHeaderValue($"\"{version}\""));

        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType());
        }

        return await httpClient.SendAsync(request, cancellationToken);
    }
}

public record SyncUserRequest
{
    [JsonPropertyName("loginProvider")]
    public required string LoginProvider { get; init; }

    [JsonPropertyName("providerKey")]
    public required string ProviderKey { get; init; }

    [JsonPropertyName("email")]
    public string? Email { get; init; }

    [JsonPropertyName("emailVerified")]
    public bool EmailVerified { get; init; }

    [JsonPropertyName("displayName")]
    public string? DisplayName { get; init; }

    [JsonPropertyName("avatarUrl")]
    public string? AvatarUrl { get; init; }
}

public record SyncUserResponse
{
    [JsonPropertyName("userId")]
    public required string UserId { get; init; }

    [JsonPropertyName("created")]
    public required bool Created { get; init; }

    [JsonPropertyName("roles")]
    public required List<string> Roles { get; init; }
}

public record CreateWorkspaceRequest
{
    public required string Name { get; init; }
    public string? Description { get; init; }
}

public record CreateWorkspaceResponse
{
    public required string Id { get; init; }
}

public record EditWorkspaceRequest
{
    public required string Name { get; init; }
    public string? Description { get; init; }
}

public record CreateProjectRequest
{
    public required string Name { get; init; }
    public string? Description { get; init; }
    public required bool IsAllAccess { get; init; }
}

public record EditProjectRequest
{
    public required string Name { get; init; }
    public string? Description { get; init; }
    public required bool IsAllAccess { get; init; }
}

public record EditProjectDatesRequest
{
    public required DateOnly? StartDate { get; init; }
    public required DateOnly? EndDate { get; init; }
}

public record EditProjectProgressRequest
{
    public required decimal Progress { get; init; }
}

public record CreateProjectResponse
{
    public required string Id { get; init; }
}

public record GetWorkspacesResponse
{
    public List<GetWorkspacesResponseItem> Workspaces { get; init; } = [];
}

public record GetWorkspacesResponseItem
{
    public Guid Id { get; init; }
    public string Version { get; init; } = null!;
    public string Name { get; init; } = null!;
    public string? Description { get; init; }
    public string RoleName { get; init; } = null!;
    public string? CreateUserId { get; init; }
    public string? CreateUserDisplayName { get; init; }
    public DateTime CreatedUtc { get; init; }
    public DateTime LastUpdatedUtc { get; init; }
    public int MemberCount { get; init; }
}

public record GetProjectsByWorkspaceIdResponse
{
    public List<GetProjectsByWorkspaceIdResponseItem> Projects { get; init; } = [];
}

public record GetProjectsByWorkspaceIdResponseItem
{
    public Guid Id { get; init; }
    public string Version { get; init; } = null!;
    public string Name { get; init; } = null!;
    public string? Description { get; init; }
    public string RoleName { get; init; } = null!;
    public bool IsAllAccess { get; init; }
    public string? CreateUserId { get; init; }
    public string? CreateUserDisplayName { get; init; }
    public DateTime CreatedUtc { get; init; }
    public DateTime LastUpdatedUtc { get; init; }
    public decimal Progress { get; set; }
    public DateTime? ArchivedUtc { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public bool IsFavorite { get; set; }
    public List<GetProjectsByWorkspaceIdResponseUser> Users { get; init; } = [];
}

public record GetProjectsByWorkspaceIdResponseUser
{
    public required string Id { get; init; }
    public string? UserName { get; init; }
    public string? DisplayName { get; init; }
    public required string RoleName { get; init; }
    public string? AvatarUrl { get; init; }
}

public record GetProjectByIdResponse
{
    public Guid Id { get; init; }
    public string Version { get; init; } = null!;
    public string Name { get; init; } = null!;
    public string? Description { get; init; }
    public string RoleName { get; init; } = null!;
    public bool IsAllAccess { get; init; }
    public string? CreateUserId { get; init; }
    public string? CreateUserDisplayName { get; init; }
    public DateTime CreatedUtc { get; init; }
    public DateTime LastUpdatedUtc { get; init; }
    public decimal Progress { get; set; }
    public DateTime? ArchivedUtc { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public List<GetProjectByIdResponseUser> Users { get; init; } = [];
}

public record GetProjectByIdResponseUser
{
    public string Id { get; init; } = null!;
    public string? UserName { get; init; }
    public string? DisplayName { get; init; }
    public string RoleName { get; init; } = null!;
    public string? AvatarUrl { get; init; }
}

public record GetTodosByProjectResponse
{
    public List<GetTodosByProjectResponseItem> Todos { get; init; } = [];
    public string? NextCursor { get; init; }
}

public record GetTodosByProjectResponseItem
{
    public Guid Id { get; set; }
    public string Version { get; init; } = null!;
    public string Text { get; set; } = null!;
    public DateOnly? DueDate { get; set; }
    public string? PrimaryAssigneeId { get; set; }
    public string? PrimaryAssigneeDisplayName { get; set; }
    public string? PrimaryAssigneeAvatarUrl { get; set; }
    public string? Notes { get; set; }
    public bool IsCompleted { get; set; }
    public DateTime? CompletedUtc { get; set; }
    public string? CreateUserId { get; set; }
    public string? CreateUserDisplayName { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime LastUpdatedUtc { get; set; }
}

public record CreateTodoRequest
{
    public required string Text { get; init; }
    public DateOnly? DueDate { get; init; }
    public string? PrimaryAssigneeId { get; init; }
    public string? Notes { get; init; }
}

public record CreateTodoResponse
{
    public required Guid Id { get; init; }
}

public record UpdateTodoRequest
{
    public required string Text { get; init; }
    public DateOnly? DueDate { get; init; }
    public string? PrimaryAssigneeId { get; init; }
    public string? Notes { get; init; }
}

public record ToggleTodoCompleteResponse
{
    public required bool IsCompleted { get; init; }
}

public record GetProjectActivitiesResponse
{
    public List<GetProjectActivitiesResponseItem> Activities { get; init; } = [];
}

public record GetProjectActivitiesResponseItem
{
    public required string UserName { get; init; }
    public string? UserAvatar { get; init; }
    public required string Description { get; init; }
    public required string ActivityType { get; init; }
    public DateTime Timestamp { get; init; }
}

// Workspace User Management
public record GetWorkspaceUsersResponse
{
    public List<GetWorkspaceUsersResponseUser> Users { get; init; } = [];
}

public record GetWorkspaceUsersResponseUser
{
    public required string UserId { get; init; }
    public string? UserName { get; init; }
    public string? DisplayName { get; init; }
    public string? Email { get; init; }
    public string? AvatarUrl { get; init; }
    public required string RoleName { get; init; }
    public DateTime JoinedUtc { get; init; }
}

public record AddWorkspaceUserRequest
{
    public required string UserId { get; init; }
    public required string RoleName { get; init; }
}

public record UpdateWorkspaceUserRequest
{
    public required string RoleName { get; init; }
}

// Project User Management
public record AddProjectUserRequest
{
    public required string UserId { get; init; }
    public required string RoleName { get; init; }
}

public record UpdateProjectUserRequest
{
    public required string RoleName { get; init; }
}

// All Access Projects
public record GetAllAccessProjectsResponse
{
    public List<GetAllAccessProjectsResponseProject> Projects { get; init; } = [];
}

public record GetAllAccessProjectsResponseProject
{
    public required Guid Id { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public decimal Progress { get; init; }
    public DateTime CreatedUtc { get; init; }
    public DateTime? ArchivedUtc { get; init; }
}
