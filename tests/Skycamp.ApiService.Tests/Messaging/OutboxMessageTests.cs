using Azure.Messaging.ServiceBus;
using Skycamp.ApiService.Common.Tracing;
using Skycamp.ApiService.Data.Messaging;
using Skycamp.ApiService.Messaging;
using System.Diagnostics;

namespace Skycamp.ApiService.Tests.Messaging;

public sealed class OutboxMessageTests
{
    [Fact]
    public void Message_takes_its_identity_type_order_and_time_from_the_event()
    {
        var integrationEvent = TestEvents.TodoDeleted();

        var message = OutboxMessage.Create(integrationEvent);

        Assert.Equal(integrationEvent.EventId, message.Id);
        Assert.Equal("todo.deleted.v1", message.Type);
        Assert.Equal(integrationEvent.ProjectId.ToString(), message.PartitionKey);
        Assert.Equal(integrationEvent.OccurredUtc, message.OccurredOnUtc);
    }

    [Fact]
    public void Trace_continues_from_the_request_through_the_row_and_the_message()
    {
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == TelemetryConstants.ActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded
        };
        ActivitySource.AddActivityListener(listener);

        var request = new Activity("request").SetIdFormat(ActivityIdFormat.W3C).Start();
        request.TraceStateString = "vendor=1";
        var row = OutboxMessage.Create(TestEvents.TodoDeleted());
        request.Stop();

        var message = new ServiceBusMessage(row.Payload) { Subject = row.Type };
        MessageTracing.Inject(row, message);
        var received = ServiceBusModelFactory.ServiceBusReceivedMessage(
            message.Body,
            subject: row.Type,
            properties: message.ApplicationProperties);
        using var processing = MessageTracing.StartProcessing(received, "subscription");

        Assert.NotNull(processing);
        Assert.Equal(request.TraceId, processing.TraceId);
        Assert.NotEqual(request.SpanId, processing.ParentSpanId);
        Assert.Equal("vendor=1", processing.TraceStateString);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 4)]
    [InlineData(5, 32)]
    [InlineData(8, 120)]
    [InlineData(1000, 120)]
    public void Retry_delay_doubles_up_to_the_maximum(int attempts, int expectedSeconds)
    {
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), new OutboxOptions().GetRetryDelay(attempts));
    }
}
