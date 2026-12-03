using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using StackExchange.Redis;
using System.Security.Claims;
using System.Security.Cryptography;

namespace Skycamp.Web.Authentication;

// Keeps tickets, and the tokens inside them, on the server. The cookie only carries the session key.
public sealed class RedisUserSessionStore(
    IConnectionMultiplexer redis,
    IDataProtectionProvider dataProtection,
    TimeProvider timeProvider) : ITicketStore, IUserSessionStore
{
    private const string KeyPrefix = "skycamp:session:";
    private static readonly TimeSpan _lockDuration = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan _lockPollInterval = TimeSpan.FromMilliseconds(50);

    private readonly TicketDataFormat _format = new(dataProtection.CreateProtector(typeof(RedisUserSessionStore).FullName!));

    private IDatabase Database => redis.GetDatabase();

    public async Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        var key = RandomNumberGenerator.GetHexString(64, lowercase: true);

        await WriteAsync(key, ticket, When.NotExists);

        return key;
    }

    public Task RenewAsync(string key, AuthenticationTicket ticket) => WriteAsync(key, ticket, When.Always);

    public Task<AuthenticationTicket?> RetrieveAsync(string key) => FindAsync(key, CancellationToken.None);

    public Task RemoveAsync(string key) => RemoveAsync(key, CancellationToken.None);

    public async Task<AuthenticationTicket?> FindAsync(string key, CancellationToken cancellationToken)
    {
        var value = await Database.StringGetAsync(KeyPrefix + key).WaitAsync(cancellationToken);

        // Unprotect returns null when the data protection key is gone, which reads as a signed-out session.
        return value.HasValue ? _format.Unprotect(value.ToString()) : null;
    }

    public Task ReplaceAsync(string key, AuthenticationTicket ticket, CancellationToken cancellationToken) =>
        WriteAsync(key, ticket, When.Exists).WaitAsync(cancellationToken);

    public Task RemoveAsync(string key, CancellationToken cancellationToken) =>
        Database.KeyDeleteAsync(KeyPrefix + key).WaitAsync(cancellationToken);

    public async Task<IAsyncDisposable> AcquireRefreshLockAsync(string key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        RedisKey lockKey = $"{KeyPrefix}{key}:refresh";
        RedisValue token = Guid.NewGuid().ToString("N");
        var deadline = timeProvider.GetUtcNow() + _lockDuration;

        // Not cancellable while Redis answers. A lock that is taken but not returned keeps everyone waiting until it expires.
        while (!await Database.LockTakeAsync(lockKey, token, _lockDuration))
        {
            if (timeProvider.GetUtcNow() >= deadline)
            {
                throw new TimeoutException("Timed out waiting for another request to refresh the session tokens.");
            }

            await Task.Delay(_lockPollInterval, timeProvider, cancellationToken);
        }

        return new RefreshLock(Database, lockKey, token);
    }

    private async Task WriteAsync(string key, AuthenticationTicket ticket, When when)
    {
        var lifetime = ticket.Properties.ExpiresUtc - timeProvider.GetUtcNow();

        if (lifetime is null || lifetime <= TimeSpan.Zero)
        {
            await RemoveAsync(key, CancellationToken.None);
            return;
        }

        // Interactive circuits have no request cookie, so they find the session through the principal.
        if (ticket.Principal.Identity is ClaimsIdentity identity && identity.FindFirst(SessionClaims.SessionKey)?.Value != key)
        {
            identity.TryRemoveClaim(identity.FindFirst(SessionClaims.SessionKey));
            identity.AddClaim(new Claim(SessionClaims.SessionKey, key));
        }

        await Database.StringSetAsync(KeyPrefix + key, _format.Protect(ticket), lifetime, when);
    }

    private sealed class RefreshLock(IDatabase database, RedisKey key, RedisValue token) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync() => await database.LockReleaseAsync(key, token);
    }
}
