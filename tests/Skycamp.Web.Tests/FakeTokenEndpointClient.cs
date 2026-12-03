using Skycamp.Web.Authentication;

namespace Skycamp.Web.Tests;

internal sealed class FakeTokenEndpointClient : ITokenEndpointClient
{
    private int _requests;

    public int Requests => _requests;

    public List<string> RefreshTokens { get; } = [];

    public Func<int, Task<TokenResponse?>> Respond { get; set; } = number =>
        Task.FromResult<TokenResponse?>(new TokenResponse
        {
            AccessToken = $"access-{number}",
            RefreshToken = $"refresh-{number}",
            ExpiresIn = 300
        });

    public async Task<TokenResponse> RequestClientCredentialsAsync(CancellationToken cancellationToken) =>
        (await Respond(Interlocked.Increment(ref _requests)))!;

    public Task<TokenResponse?> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        lock (RefreshTokens)
        {
            RefreshTokens.Add(refreshToken);
        }

        return Respond(Interlocked.Increment(ref _requests));
    }
}
