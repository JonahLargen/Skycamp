using Microsoft.AspNetCore.WebUtilities;

namespace Skycamp.Web.Api.Projects;

public sealed class ProjectsApiClient(HttpClient httpClient) : ApiClient(httpClient)
{
    public Task<ApiResult<List<ProjectItem>>> ListAsync(Guid workspaceId, ProjectQuery query, CancellationToken cancellationToken = default)
    {
        var url = QueryHelpers.AddQueryString($"{Url(workspaceId)}/v1", new Dictionary<string, string?>
        {
            ["status"] = query.Status.ToString(),
            ["isFavorite"] = query.FavoritesOnly ? "true" : null,
            ["search"] = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim(),
            ["sort"] = query.Sort.ToString(),
            ["order"] = query.Sort is ProjectSort.LastUpdated or ProjectSort.Created ? "Desc" : "Asc"
        });

        return GetAllAsync<ProjectsResponse, ProjectItem>(url, page => (page.Projects, page.NextCursor), cancellationToken);
    }

    public Task<ApiResult<ProjectDetails>> GetAsync(Guid workspaceId, Guid projectId, CancellationToken cancellationToken = default) =>
        GetAsync<ProjectDetails>($"{Url(workspaceId)}/{projectId}/v1", cancellationToken);

    public Task<ApiResult<CreatedResponse>> CreateAsync(Guid workspaceId, ProjectRequest request, CancellationToken cancellationToken = default) =>
        CreateAsync<CreatedResponse>($"{Url(workspaceId)}/v1", request, cancellationToken);

    public Task<ApiResult> UpdateAsync(Guid workspaceId, Guid projectId, string version, ProjectRequest request, CancellationToken cancellationToken = default) =>
        ChangeAsync(HttpMethod.Put, $"{Url(workspaceId)}/{projectId}/v1", version, request, cancellationToken);

    public Task<ApiResult> UpdateDatesAsync(Guid workspaceId, Guid projectId, string version, ProjectDatesRequest request, CancellationToken cancellationToken = default) =>
        ChangeAsync(HttpMethod.Post, $"{Url(workspaceId)}/{projectId}/updatedates/v1", version, request, cancellationToken);

    public Task<ApiResult> ClearDatesAsync(Guid workspaceId, Guid projectId, string version, CancellationToken cancellationToken = default) =>
        ChangeAsync(HttpMethod.Post, $"{Url(workspaceId)}/{projectId}/deletedates/v1", version, null, cancellationToken);

    public Task<ApiResult> UpdateProgressAsync(Guid workspaceId, Guid projectId, string version, decimal progress, CancellationToken cancellationToken = default) =>
        ChangeAsync(HttpMethod.Post, $"{Url(workspaceId)}/{projectId}/updateprogress/v1", version, new ProjectProgressRequest(progress), cancellationToken);

    public Task<ApiResult> DeleteAsync(Guid workspaceId, Guid projectId, string version, CancellationToken cancellationToken = default) =>
        ChangeAsync(HttpMethod.Delete, $"{Url(workspaceId)}/{projectId}/v1", version, null, cancellationToken);

    public Task<ApiResult> ArchiveAsync(Guid workspaceId, Guid projectId, CancellationToken cancellationToken = default) =>
        PostAsync($"{Url(workspaceId)}/{projectId}/archive/v1", null, cancellationToken);

    public Task<ApiResult> UnarchiveAsync(Guid workspaceId, Guid projectId, CancellationToken cancellationToken = default) =>
        PostAsync($"{Url(workspaceId)}/{projectId}/unarchive/v1", null, cancellationToken);

    public Task<ApiResult> ToggleFavoriteAsync(Guid workspaceId, Guid projectId, CancellationToken cancellationToken = default) =>
        PostAsync($"{Url(workspaceId)}/{projectId}/toggle-favorite/v1", null, cancellationToken);

    public Task<ApiResult<List<AllAccessProject>>> ListAllAccessAsync(Guid workspaceId, CancellationToken cancellationToken = default) =>
        GetAllAsync<AllAccessResponse, AllAccessProject>(
            $"/projectmanagement/workspaces/{workspaceId}/all-access-projects/v1",
            page => (page.Projects, page.NextCursor),
            cancellationToken);

    public Task<ApiResult> JoinAsync(Guid workspaceId, Guid projectId, CancellationToken cancellationToken = default) =>
        PostAsync($"{Url(workspaceId)}/{projectId}/join/v1", null, cancellationToken);

    private static string Url(Guid workspaceId) => $"/projectmanagement/workspaces/{workspaceId}/projects";

    private sealed record ProjectsResponse(List<ProjectItem> Projects, string? NextCursor);

    private sealed record AllAccessResponse(List<AllAccessProject> Projects, string? NextCursor);
}
