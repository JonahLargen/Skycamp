using Azure.Messaging.ServiceBus;
using Skycamp.ApiService.Common.Tracing;
using Skycamp.ApiService.Data.Messaging;
using System.Diagnostics;

namespace Skycamp.ApiService.Messaging;

public static class MessageTracing
{
    public const string TraceParentProperty = "traceparent";
    public const string TraceStateProperty = "tracestate";

    // The publisher runs long after the request ended, so the parent comes from the stored row.
    public static void Inject(OutboxMessage row, ServiceBusMessage message)
    {
        var parent = Parse(row.TraceParent, row.TraceState);

        using var activity = parent == default
            ? null
            : TelemetryConstants.ActivitySource.StartActivity($"create {row.Type}", ActivityKind.Producer, parent);

        SetMessageTags(activity, row.Id.ToString(), MessagingEntities.OutboxTopic, "create");

        var traceParent = activity?.Id ?? row.TraceParent;

        if (traceParent is null)
        {
            return;
        }

        message.ApplicationProperties[TraceParentProperty] = traceParent;

        if (row.TraceState is not null)
        {
            message.ApplicationProperties[TraceStateProperty] = row.TraceState;
        }
    }

    public static Activity? StartProcessing(ServiceBusReceivedMessage message, string subscription)
    {
        message.ApplicationProperties.TryGetValue(TraceParentProperty, out var traceParent);
        message.ApplicationProperties.TryGetValue(TraceStateProperty, out var traceState);

        var activity = TelemetryConstants.ActivitySource.StartActivity(
            $"process {message.Subject}",
            ActivityKind.Consumer,
            Parse(traceParent as string, traceState as string));

        SetMessageTags(activity, message.MessageId, subscription, "process");
        activity?.SetTag("messaging.servicebus.message.delivery_count", message.DeliveryCount);

        return activity;
    }

    private static ActivityContext Parse(string? traceParent, string? traceState)
    {
        return ActivityContext.TryParse(traceParent, traceState, isRemote: true, out var context) ? context : default;
    }

    private static void SetMessageTags(Activity? activity, string messageId, string destination, string operation)
    {
        activity?.SetTag("messaging.system", "servicebus");
        activity?.SetTag("messaging.destination.name", destination);
        activity?.SetTag("messaging.operation.name", operation);
        activity?.SetTag("messaging.message.id", messageId);
    }
}
