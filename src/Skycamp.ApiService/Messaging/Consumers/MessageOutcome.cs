namespace Skycamp.ApiService.Messaging;

public abstract record MessageOutcome
{
    public sealed record Completed : MessageOutcome;

    // Retrying cannot succeed.
    public sealed record Rejected(string Reason, string Description) : MessageOutcome;

    public sealed record Failed(Exception Exception) : MessageOutcome;
}
