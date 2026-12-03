using Skycamp.Web.Authentication;
using System.Net.Http.Headers;

namespace Skycamp.Web.Api.Users;

// Calls the endpoints that are reserved for the service account of the web app.
public sealed class UserDirectoryApiClient(HttpClient httpClient, ServiceTokenProvider tokens) : ApiClient(httpClient)
{
    public async Task<ApiResult<SyncUserResponse>> SyncUserAsync(SyncUserRequest request, CancellationToken cancellationToken = default)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, "/users/sync/v1") { Content = JsonContent.Create(request) };

        return await SendAsServiceAsync<SyncUserResponse>(message, cancellationToken);
    }

    public Task<ApiResult<UserProfile>> GetUserByIdAsync(string userId, CancellationToken cancellationToken = default) =>
        SendAsServiceAsync<UserProfile>(new HttpRequestMessage(HttpMethod.Get, $"/users/{Uri.EscapeDataString(userId)}/v1"), cancellationToken);

    private async Task<ApiResult<T>> SendAsServiceAsync<T>(HttpRequestMessage message, CancellationToken cancellationToken)
    {
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await tokens.GetAccessTokenAsync(cancellationToken));

        return await SendAsync<T>(message, cancellationToken);
    }
}
