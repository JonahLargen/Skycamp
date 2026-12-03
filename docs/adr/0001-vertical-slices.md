# 1. Vertical slices with FastEndpoints

## Context

Most changes to the API concern one operation from the route to the query. With layers, such a change touches several shared classes whose other callers have to be considered.

## Decision

Each operation is a folder in `Features/{Area}/{Operation}` with one endpoint and one message with its validator and handler. Handlers use the `DbContext` directly. Commands and queries travel over the FastEndpoints command bus, whose middleware provides telemetry, validation, transactions and idempotency.

`IQuery` and `IWriteMessage` mark reads and writes. The pipeline uses them to choose a read-only context or a transaction.

Code that several slices need lives in `Common` or `Data`. Slices do not reference each other, which the [architecture tests](../../tests/Skycamp.ArchitectureTests/FeatureSliceTests.cs) check.

## Consequences

- A change to one operation stays in its folder.
- Similar request and response types are repeated between slices.
- Rules that span slices, such as access checks and board placement, need a deliberate place in `Common`.
- The API depends on FastEndpoints for routing and for the command bus.
