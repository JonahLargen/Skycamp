using Skycamp.Web.Authentication;
using System.Net.Http.Headers;

namespace Skycamp.Web.Api;

// Calls the endpoints that are reserved for the service account of the web app.
public sealed class UserDirectoryApiClient(HttpClient httpClient, ServiceTokenProvider tokens) : BaseApiClient
{
    public async Task<ApiDataResult<SyncUserResponse>> SyncUserAsync(SyncUserRequest request, CancellationToken cancellationToken = default)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, "/users/sync/v1")
        {
            Content = JsonContent.Create(request)
        };

        return await SendAsync<SyncUserResponse>(message, cancellationToken);
    }

    public async Task<ApiDataResult<GetUserByIdResponse>> GetUserByIdAsync(string userId, CancellationToken cancellationToken = default)
    {
        using var message = new HttpRequestMessage(HttpMethod.Get, $"/users/{Uri.EscapeDataString(userId)}/v1");

        return await SendAsync<GetUserByIdResponse>(message, cancellationToken);
    }

    private async Task<ApiDataResult<T>> SendAsync<T>(HttpRequestMessage message, CancellationToken cancellationToken)
    {
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await tokens.GetAccessTokenAsync(cancellationToken));

        using var response = await httpClient.SendAsync(message, cancellationToken);

        return await CreateApiDataResultAsync<T>(response);
    }
}

public record GetUserByIdResponse
{
    public required string Id { get; init; }
    public string? UserName { get; init; }
    public string? DisplayName { get; init; }
    public string? Email { get; init; }
    public string? AvatarUrl { get; init; }
    public DateTime CreatedUtc { get; init; }
}
