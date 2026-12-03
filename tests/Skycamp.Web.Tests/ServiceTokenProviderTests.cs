using Microsoft.Extensions.Time.Testing;
using Skycamp.Web.Authentication;

namespace Skycamp.Web.Tests;

public sealed class ServiceTokenProviderTests : IDisposable
{
    private readonly FakeTimeProvider _time = new();
    private readonly FakeTokenEndpointClient _endpoint = new();
    private readonly ServiceTokenProvider _provider;

    public ServiceTokenProviderTests() => _provider = new ServiceTokenProvider(_endpoint, _time);

    public void Dispose() => _provider.Dispose();

    [Fact]
    public async Task Concurrent_callers_share_one_request()
    {
        var release = new TaskCompletionSource<TokenResponse?>();
        _endpoint.Respond = _ => release.Task;

        var calls = Enumerable.Range(0, 20)
            .Select(_ => _provider.GetAccessTokenAsync(TestContext.Current.CancellationToken))
            .ToList();
        release.SetResult(new TokenResponse { AccessToken = "shared", ExpiresIn = 300 });

        Assert.All(await Task.WhenAll(calls), token => Assert.Equal("shared", token));
        Assert.Equal(1, _endpoint.Requests);
    }

    [Fact]
    public async Task Token_is_renewed_before_it_expires()
    {
        Assert.Equal("access-1", await _provider.GetAccessTokenAsync(TestContext.Current.CancellationToken));

        _time.Advance(TimeSpan.FromSeconds(239));
        Assert.Equal("access-1", await _provider.GetAccessTokenAsync(TestContext.Current.CancellationToken));

        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal("access-2", await _provider.GetAccessTokenAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Failed_request_does_not_block_the_next_caller()
    {
        _endpoint.Respond = _ => throw new HttpRequestException("down");
        await Assert.ThrowsAsync<HttpRequestException>(() => _provider.GetAccessTokenAsync(TestContext.Current.CancellationToken));

        _endpoint.Respond = _ => Task.FromResult<TokenResponse?>(new TokenResponse { AccessToken = "recovered", ExpiresIn = 300 });

        Assert.Equal("recovered", await _provider.GetAccessTokenAsync(TestContext.Current.CancellationToken));
    }
}
