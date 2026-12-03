namespace Skycamp.Web.Api.Workspaces;

public sealed class WorkspaceMembersApiClient(HttpClient httpClient) : ApiClient(httpClient)
{
    public async Task<ApiResult<List<WorkspaceMember>>> ListAsync(Guid workspaceId, CancellationToken cancellationToken = default)
    {
        var result = await GetAsync<MembersResponse>($"{Url(workspaceId)}/v1", cancellationToken);

        return result.IsSuccess ? result.Data.Users : result.Error;
    }

    public Task<ApiResult> AddAsync(Guid workspaceId, MemberRequest request, CancellationToken cancellationToken = default) =>
        PostAsync($"{Url(workspaceId)}/v1", request, cancellationToken);

    public Task<ApiResult> ChangeRoleAsync(Guid workspaceId, string userId, string role, CancellationToken cancellationToken = default) =>
        PutAsync($"{Url(workspaceId)}/{Uri.EscapeDataString(userId)}/v1", new MemberRoleRequest(role), cancellationToken);

    public Task<ApiResult> RemoveAsync(Guid workspaceId, string userId, CancellationToken cancellationToken = default) =>
        DeleteAsync($"{Url(workspaceId)}/{Uri.EscapeDataString(userId)}/v1", cancellationToken);

    private static string Url(Guid workspaceId) => $"/projectmanagement/workspaces/{workspaceId}/users";

    private sealed record MembersResponse(List<WorkspaceMember> Users);
}
