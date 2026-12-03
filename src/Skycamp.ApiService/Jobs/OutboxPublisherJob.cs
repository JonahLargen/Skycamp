using Hangfire;
using Skycamp.ApiService.Messaging;

namespace Skycamp.ApiService.Jobs;

public sealed class OutboxPublisherJob(OutboxPublisher publisher)
{
    // The next run retries. Runs may overlap, because each claims different rows.
    [AutomaticRetry(Attempts = 0)]
    public Task PublishUnprocessedMessagesAsync(CancellationToken cancellationToken)
    {
        return publisher.PublishPendingAsync(cancellationToken);
    }
}
