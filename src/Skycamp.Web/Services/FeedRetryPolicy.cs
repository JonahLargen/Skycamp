using Microsoft.AspNetCore.SignalR.Client;

namespace Skycamp.Web.Services;

// Never gives up. The delays grow to a limit and vary, so that the pages of one server do not all return at the same moment.
public sealed class FeedRetryPolicy : IRetryPolicy
{
    private const int MaxDoublings = 5;

    private static readonly TimeSpan _firstDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan _maxDelay = TimeSpan.FromSeconds(30);

    public TimeSpan? NextRetryDelay(RetryContext retryContext)
    {
        var doublings = (int)Math.Min(retryContext.PreviousRetryCount, MaxDoublings);
        var delay = Math.Min(_firstDelay.TotalSeconds * (1 << doublings), _maxDelay.TotalSeconds);

        return TimeSpan.FromSeconds(delay * (0.5 + (Random.Shared.NextDouble() / 2)));
    }
}
