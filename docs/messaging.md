# Messaging

Commands store [integration events](../src/Skycamp.Contracts/Events) as outbox rows in their own transaction. The publisher sends them to the `outbox` topic, and three subscriptions consume them.

| Subscription | Consumer | Effect | Repeats are recognized by |
|---|---|---|---|
| `outbox-subscription-activity` | [ProjectActivityRecorder](../src/Skycamp.ApiService/Messaging/Consumers/ProjectActivityRecorder.cs) | Activity of a project | Inbox |
| `outbox-subscription-notifications` | [NotificationRecorder](../src/Skycamp.ApiService/Messaging/Consumers/NotificationRecorder.cs) | Stored notifications | Inbox, unique index on user and source |
| `outbox-subscription-feed` | [FeedBroadcaster](../src/Skycamp.ApiService/Messaging/Consumers/FeedBroadcaster.cs) | SignalR push | Event id on the feed page |

## Delivery guarantees

An event is stored exactly when its change is committed. From there, delivery is at least once:

- A publisher that stops between the send and the update sends again after its lease expires, with the same `MessageId`. The topic drops a repeat within its duplicate detection window of five minutes.
- The inbox record is saved together with the consumer's changes. A second delivery finds it, or fails on its key, and does nothing. Inbox rows are kept for 30 days.
- Pushes to browsers are best effort. A push that fails is not repeated. A [connection](../src/Skycamp.Web/Services/FeedConnection.cs) that was away reconnects without limit, and the page then loads what it missed from the API.

Messages live for one hour on the topic. A message that expires goes to the dead letter queue of the activity and notification subscriptions. The feed subscription drops it.

Duplicate detection and the message lifetime are set for the emulator in [AppHost.cs](../src/Skycamp.AppHost/AppHost.cs). A real namespace needs the same settings.

## Publishing

[OutboxSignalListener](../src/Skycamp.ApiService/BackgroundServices/OutboxSignalListener.cs) publishes right after a commit. A recurring Hangfire job covers retries, other replicas and lost signals. It runs every five seconds, and the Hangfire server polls its schedules at the same interval.

[OutboxStore](../src/Skycamp.ApiService/Messaging/Outbox/OutboxStore.cs) claims a batch by writing a lease to the rows. Claiming and settling run under one application lock, which is not held while talking to the broker. Several replicas can publish at the same time.

## Ordering

The partition key is the project id, or the workspace id for workspace role changes. It becomes the Service Bus session id.

- Rows of a partition are sent in insert order. A row that is leased or waiting for a retry holds back later rows of its partition.
- Each session is processed one message at a time. An abandoned message is the next one its session receives.
- Two transactions that write to one partition at the same time have no defined order.
- A dead lettered message no longer holds anything back, so later events overtake it.

## Retries and dead letters

| Where | Retry | Ends in |
|---|---|---|
| Broker unreachable | Exponential, 2 seconds to 2 minutes, without limit | Never dead letters |
| Broker rejects the message | Same delays, after sending the batch one by one to find it | Outbox row with `DeadLetteredOnUtc` at the 8th rejection |
| Message larger than a batch | None | Outbox row dead lettered at once |
| Consumer throws | 100 ms doubling up to 10 seconds, with the session held | Dead letter queue after 10 deliveries |
| Unknown type or malformed payload | None | Dead letter queue at once |

The property `LastError` of a message that failed too often keeps the last exception. A rejected message has the reason `UnknownEventType` or `MalformedPayload`. The cleanup job never deletes dead lettered outbox rows.

## Contracts

An event type has a versioned name such as `project.created.v1`, which is the message subject. [IntegrationEventContractTests](../tests/Skycamp.ApiService.Tests/Messaging/IntegrationEventContractTests.cs) pin the JSON. Unknown properties are ignored, so fields can be added. A change that breaks readers needs a new version, and consumers have to be deployed before anything publishes it, because an unknown type is dead lettered.

## Recipients of the feed

The members of the project are looked up when the event is processed. The creation and deletion of an all-access project go to the whole workspace. `project.deleted` carries the former members, and the feed consumer removes them from the event before the push. Other deletions reach the former members that are still in the workspace, or all of them when the workspace is gone.

## Tracing

The outbox row stores the trace context of the request, and the publisher and the consumers continue it.

## Replay

Fix the cause first. Replayed events arrive after later events of their project.

### Outbox rows

`skycamp.outbox.dead_lettered` counts these. List them:

```sql
SELECT Id, Type, PartitionKey, Attempts, Rejections, LEFT(LastError, 200) AS LastError
FROM messaging.OutboxMessages
WHERE DeadLetteredOnUtc IS NOT NULL
ORDER BY Sequence;
```

Return one to the queue:

```sql
UPDATE messaging.OutboxMessages
SET DeadLetteredOnUtc = NULL, Attempts = 0, Rejections = 0, NextAttemptOnUtc = NULL
WHERE Id = @id AND DeadLetteredOnUtc IS NOT NULL;
```

The recurring job publishes it. Check that `ProcessedOnUtc` is set.

### Dead letter queues

Save this as `replay.cs` outside the repository and set `SERVICE_BUS` to the connection string:

```csharp
#:package Azure.Messaging.ServiceBus@7.*

using Azure.Messaging.ServiceBus;

var started = DateTimeOffset.UtcNow;
await using var client = new ServiceBusClient(Environment.GetEnvironmentVariable("SERVICE_BUS"));
await using var sender = client.CreateSender("outbox");
await using var receiver = client.CreateReceiver("outbox", args[0], new ServiceBusReceiverOptions { SubQueue = SubQueue.DeadLetter });

while (await receiver.ReceiveMessageAsync(TimeSpan.FromSeconds(5)) is { } message && message.EnqueuedTime < started)
{
    Console.WriteLine($"{message.MessageId} {message.Subject} {message.DeadLetterReason}");

    // The topic drops a MessageId that it has seen within five minutes. Consumers compare the eventId in the body.
    await sender.SendMessageAsync(new ServiceBusMessage(message) { MessageId = Guid.NewGuid().ToString() });
    await receiver.CompleteMessageAsync(message);
}
```

```bash
dotnet run replay.cs outbox-subscription-activity
```

- The topic delivers a replayed message to all three subscriptions. The inbox makes the consumers that already applied it skip it, and the feed pushes it again.
- Replay within the inbox retention of 30 days. Later, an event that was applied would be applied again.
- A message that fails again returns to the dead letter queue with a new time, so the loop ends. The message that ended the loop stays locked until its lock expires.
