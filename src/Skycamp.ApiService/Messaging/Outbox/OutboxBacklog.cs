namespace Skycamp.ApiService.Messaging;

public sealed record OutboxBacklog(int Depth, DateTime? OldestOccurredOnUtc, int DeadLettered)
{
    public TimeSpan GetAge(TimeProvider timeProvider)
    {
        var age = timeProvider.GetUtcNow().UtcDateTime - OldestOccurredOnUtc;

        return age > TimeSpan.Zero ? age.Value : TimeSpan.Zero;
    }
}
