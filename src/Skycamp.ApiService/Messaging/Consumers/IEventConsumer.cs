using Skycamp.Contracts.Events;

namespace Skycamp.ApiService.Messaging;

// Runs at least once per event. Throwing retries the message.
public interface IEventConsumer<in TEvent>
    where TEvent : IIntegrationEvent
{
    Task HandleAsync(TEvent integrationEvent, CancellationToken cancellationToken);
}
