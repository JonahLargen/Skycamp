namespace Skycamp.Web.Authentication;

// Registered as a singleton. The semaphore makes concurrent callers share one token request.
public sealed class ServiceTokenProvider(ITokenEndpointClient tokenEndpoint, TimeProvider timeProvider) : IDisposable
{
    private static readonly TimeSpan _expiryMargin = TimeSpan.FromMinutes(1);

    private readonly SemaphoreSlim _requestLock = new(1, 1);

    // A single reference, so readers never see the token of one response with the expiry of another.
    private volatile CachedToken? _cached;

    public async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        if (_cached is { } cached && IsFresh(cached))
        {
            return cached.AccessToken;
        }

        await _requestLock.WaitAsync(cancellationToken);

        try
        {
            if (_cached is { } current && IsFresh(current))
            {
                return current.AccessToken;
            }

            var response = await tokenEndpoint.RequestClientCredentialsAsync(cancellationToken);

            _cached = new CachedToken(response.AccessToken, timeProvider.GetUtcNow().AddSeconds(response.ExpiresIn));

            return response.AccessToken;
        }
        finally
        {
            _requestLock.Release();
        }
    }

    public void Dispose() => _requestLock.Dispose();

    private bool IsFresh(CachedToken token) => token.ExpiresAt - _expiryMargin > timeProvider.GetUtcNow();

    private sealed record CachedToken(string AccessToken, DateTimeOffset ExpiresAt);
}
