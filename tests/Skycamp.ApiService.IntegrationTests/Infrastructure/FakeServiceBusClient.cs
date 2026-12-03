using Azure.Messaging.ServiceBus;
using System.Collections.Concurrent;

namespace Skycamp.ApiService.IntegrationTests.Infrastructure;

public sealed class FakeServiceBusClient : ServiceBusClient
{
    public ConcurrentQueue<ServiceBusMessage> Sent { get; } = new();

    public override ServiceBusSender CreateSender(string queueOrTopicName) => new FakeSender(Sent);

    private sealed class FakeSender(ConcurrentQueue<ServiceBusMessage> sent) : ServiceBusSender
    {
        public override Task SendMessageAsync(ServiceBusMessage message, CancellationToken cancellationToken = default)
        {
            sent.Enqueue(message);

            return Task.CompletedTask;
        }

#pragma warning disable CA2215 // The base implementation closes a connection that the mocking constructor leaves null.
        public override ValueTask DisposeAsync() => ValueTask.CompletedTask;
#pragma warning restore CA2215
    }
}
