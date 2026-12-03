# 2. Outbox and Service Bus sessions

## Context

The feed, activities and notifications follow from changes to projects and todos. Publishing to the broker inside a request either loses events or announces changes that are rolled back. The events of one project also have to arrive in order, so that a completion does not precede the creation.

## Decision

Commands store events as outbox rows in their transaction. A publisher leases rows, sends them and marks them. It keeps the insert order within a partition, which is the project, and uses the partition as the Service Bus session id.

A signal after the commit starts the publisher at once. A recurring Hangfire job covers everything the signal misses.

Consumers that write to the database record the event id in an inbox with their changes. The feed consumer has no inbox, because a push cannot share a transaction.

An unreachable broker is retried without limit. Only a message that the broker rejects repeatedly is dead lettered in the outbox.

## Consequences

- Requests do not depend on the broker.
- Delivery is at least once, and every consumer has to tolerate repeats.
- A failing message holds back the events of its project. Each consumer processes up to eight sessions at a time.
- Concurrent transactions on one project have no defined order between them.
- Sessions cannot be turned on for an existing subscription, which has to be recreated.
- Dead letters need someone to replay them, see the [runbook](../messaging.md#replay).
