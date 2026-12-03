using Skycamp.Web.Api.Workspaces;

namespace Skycamp.Web.Api.Projects;

public sealed class ProjectMembersApiClient(HttpClient httpClient) : ApiClient(httpClient)
{
    public Task<ApiResult> AddAsync(Guid workspaceId, Guid projectId, MemberRequest request, CancellationToken cancellationToken = default) =>
        PostAsync($"{Url(workspaceId, projectId)}/v1", request, cancellationToken);

    public Task<ApiResult> ChangeRoleAsync(Guid workspaceId, Guid projectId, string userId, string role, CancellationToken cancellationToken = default) =>
        PutAsync($"{Url(workspaceId, projectId)}/{Uri.EscapeDataString(userId)}/v1", new MemberRoleRequest(role), cancellationToken);

    public Task<ApiResult> RemoveAsync(Guid workspaceId, Guid projectId, string userId, CancellationToken cancellationToken = default) =>
        DeleteAsync($"{Url(workspaceId, projectId)}/{Uri.EscapeDataString(userId)}/v1", cancellationToken);

    private static string Url(Guid workspaceId, Guid projectId) => $"/projectmanagement/workspaces/{workspaceId}/projects/{projectId}/users";
}
