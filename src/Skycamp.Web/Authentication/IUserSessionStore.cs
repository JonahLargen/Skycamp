using Microsoft.AspNetCore.Authentication;

namespace Skycamp.Web.Authentication;

public interface IUserSessionStore
{
    Task<AuthenticationTicket?> FindAsync(string key, CancellationToken cancellationToken);

    // Does nothing when the session no longer exists, so that a sign-out cannot be undone by a concurrent refresh.
    Task ReplaceAsync(string key, AuthenticationTicket ticket, CancellationToken cancellationToken);

    Task RemoveAsync(string key, CancellationToken cancellationToken);

    Task<IAsyncDisposable> AcquireRefreshLockAsync(string key, CancellationToken cancellationToken);
}
