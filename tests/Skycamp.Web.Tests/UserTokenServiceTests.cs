using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Skycamp.Web.Authentication;
using System.Globalization;
using System.Security.Claims;

namespace Skycamp.Web.Tests;

public sealed class UserTokenServiceTests : IDisposable
{
    private const string Key = "session";

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private readonly FakeTokenEndpointClient _endpoint = new();
    private readonly InMemorySessionStore _sessions = new();
    private readonly UserTokenService _service;

    public UserTokenServiceTests() =>
        _service = new UserTokenService(_sessions, _endpoint, _time, NullLogger<UserTokenService>.Instance);

    public void Dispose() => _sessions.Dispose();

    [Fact]
    public async Task Fresh_token_is_returned_without_a_refresh()
    {
        AddSession(TimeSpan.FromMinutes(5));

        Assert.Equal("access-0", await GetTokenAsync());
        Assert.Equal(0, _endpoint.Requests);
    }

    [Fact]
    public async Task Concurrent_callers_spend_the_refresh_token_once()
    {
        AddSession(TimeSpan.FromSeconds(10));
        var release = new TaskCompletionSource<TokenResponse?>();
        _endpoint.Respond = _ => release.Task;

        var calls = Enumerable.Range(0, 10).Select(_ => GetTokenAsync()).ToList();
        release.SetResult(new TokenResponse { AccessToken = "access-1", RefreshToken = "refresh-1", ExpiresIn = 300 });

        Assert.All(await Task.WhenAll(calls), token => Assert.Equal("access-1", token));
        Assert.Equal(["refresh-0"], _endpoint.RefreshTokens);
    }

    [Fact]
    public async Task Rotated_refresh_token_is_used_next_time()
    {
        AddSession(TimeSpan.FromSeconds(10));

        Assert.Equal("access-1", await GetTokenAsync());
        _time.Advance(TimeSpan.FromMinutes(10));
        Assert.Equal("access-2", await GetTokenAsync());

        Assert.Equal(["refresh-0", "refresh-1"], _endpoint.RefreshTokens);
    }

    [Fact]
    public async Task Rejected_refresh_token_ends_the_session()
    {
        AddSession(TimeSpan.Zero);
        _endpoint.Respond = _ => Task.FromResult<TokenResponse?>(null);

        Assert.Null(await GetTokenAsync());
        Assert.Empty(_sessions.Tickets);
    }

    [Fact]
    public async Task Failed_refresh_keeps_the_session()
    {
        AddSession(TimeSpan.Zero);
        _endpoint.Respond = _ => throw new HttpRequestException("down");

        await Assert.ThrowsAsync<HttpRequestException>(GetTokenAsync);
        Assert.Contains(Key, _sessions.Tickets.Keys);
    }

    [Fact]
    public async Task Refresh_does_not_restore_a_session_that_was_signed_out_meanwhile()
    {
        AddSession(TimeSpan.Zero);
        _endpoint.Respond = number =>
        {
            _sessions.Tickets.Clear();

            return Task.FromResult<TokenResponse?>(new TokenResponse { AccessToken = $"access-{number}", ExpiresIn = 300 });
        };

        await GetTokenAsync();

        Assert.Empty(_sessions.Tickets);
    }

    private Task<string?> GetTokenAsync() => _service.GetAccessTokenAsync(Key, TestContext.Current.CancellationToken);

    private void AddSession(TimeSpan remaining)
    {
        var properties = new AuthenticationProperties();
        properties.StoreTokens(
        [
            new AuthenticationToken { Name = "access_token", Value = "access-0" },
            new AuthenticationToken { Name = "refresh_token", Value = "refresh-0" },
            new AuthenticationToken
            {
                Name = "expires_at",
                Value = (_time.GetUtcNow() + remaining).ToString("o", CultureInfo.InvariantCulture)
            }
        ]);

        _sessions.Tickets[Key] = new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity("test")), properties, "test");
    }

    private sealed class InMemorySessionStore : IUserSessionStore, IDisposable
    {
        private readonly SemaphoreSlim _lock = new(1, 1);

        public Dictionary<string, AuthenticationTicket> Tickets { get; } = [];

        public Task<AuthenticationTicket?> FindAsync(string key, CancellationToken cancellationToken) =>
            Task.FromResult(Tickets.GetValueOrDefault(key)?.Clone());

        public Task ReplaceAsync(string key, AuthenticationTicket ticket, CancellationToken cancellationToken)
        {
            if (Tickets.ContainsKey(key))
            {
                Tickets[key] = ticket;
            }

            return Task.CompletedTask;
        }

        public Task RemoveAsync(string key, CancellationToken cancellationToken)
        {
            Tickets.Remove(key);

            return Task.CompletedTask;
        }

        public async Task<IAsyncDisposable> AcquireRefreshLockAsync(string key, CancellationToken cancellationToken)
        {
            await _lock.WaitAsync(cancellationToken);

            return new Releaser(_lock);
        }

        public void Dispose() => _lock.Dispose();

        private sealed class Releaser(SemaphoreSlim semaphore) : IAsyncDisposable
        {
            public ValueTask DisposeAsync()
            {
                semaphore.Release();

                return ValueTask.CompletedTask;
            }
        }
    }
}
