namespace Skycamp.Contracts.Feed;

// Delivery is at least once. Clients drop a message whose EventId they already hold.
public sealed record FeedMessage(Guid EventId, string Type, string Payload);
