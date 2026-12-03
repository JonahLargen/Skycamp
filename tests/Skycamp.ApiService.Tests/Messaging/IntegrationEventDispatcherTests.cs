using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.DependencyInjection;
using Skycamp.ApiService.Messaging;
using Skycamp.Contracts.Events;
using Skycamp.Contracts.Serialization;

namespace Skycamp.ApiService.Tests.Messaging;

public sealed class IntegrationEventDispatcherTests : IDisposable
{
    private readonly RecordingConsumer _consumer = new();
    private readonly ServiceProvider _provider;

    public IntegrationEventDispatcherTests()
    {
        _provider = new ServiceCollection()
            .AddMetrics()
            .AddSingleton(TimeProvider.System)
            .AddSingleton<MessagingMetrics>()
            .AddSingleton(typeof(IntegrationEventDispatcher<,>))
            .AddSingleton(_consumer)
            .BuildServiceProvider();
    }

    [Fact]
    public async Task Event_reaches_the_consumer()
    {
        var integrationEvent = TestEvents.TodoDeleted();

        var outcome = await DispatchAsync("todo.deleted.v1", IntegrationEventSerializer.Serialize(integrationEvent));

        Assert.IsType<MessageOutcome.Completed>(outcome);
        Assert.Equal(integrationEvent, Assert.Single(_consumer.Events));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("todo.deleted.v2")]
    [InlineData("Skycamp.Contracts.Events.TodoDeletedEventV1")]
    public async Task Unknown_type_is_rejected(string? subject)
    {
        var outcome = await DispatchAsync(subject, IntegrationEventSerializer.Serialize(TestEvents.TodoDeleted()));

        Assert.Equal("UnknownEventType", Assert.IsType<MessageOutcome.Rejected>(outcome).Reason);
        Assert.Empty(_consumer.Events);
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{")]
    [InlineData("{}")]
    [InlineData("[]")]
    public async Task Malformed_payload_is_rejected(string payload)
    {
        var outcome = await DispatchAsync("todo.deleted.v1", payload);

        Assert.Equal("MalformedPayload", Assert.IsType<MessageOutcome.Rejected>(outcome).Reason);
        Assert.Empty(_consumer.Events);
    }

    [Fact]
    public async Task Consumer_exception_is_a_failure()
    {
        _consumer.Exception = new TimeoutException();

        var outcome = await DispatchAsync("todo.deleted.v1", IntegrationEventSerializer.Serialize(TestEvents.TodoDeleted()));

        Assert.Same(_consumer.Exception, Assert.IsType<MessageOutcome.Failed>(outcome).Exception);
    }

    public void Dispose() => _provider.Dispose();

    private Task<MessageOutcome> DispatchAsync(string? subject, string payload)
    {
        var message = ServiceBusModelFactory.ServiceBusReceivedMessage(BinaryData.FromString(payload), messageId: "1", subject: subject);

        return _provider.GetRequiredService<IntegrationEventDispatcher<ProjectEvent, RecordingConsumer>>()
            .DispatchAsync(message, "subscription", TestContext.Current.CancellationToken);
    }

    private sealed class RecordingConsumer : IEventConsumer<ProjectEvent>
    {
        public List<ProjectEvent> Events { get; } = [];

        public Exception? Exception { get; set; }

        public Task HandleAsync(ProjectEvent integrationEvent, CancellationToken cancellationToken)
        {
            Events.Add(integrationEvent);

            return Exception is null ? Task.CompletedTask : Task.FromException(Exception);
        }
    }
}
