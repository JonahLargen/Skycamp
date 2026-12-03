namespace Skycamp.Web.Api;

public sealed record CreatedResponse
{
    public required Guid Id { get; init; }
}
