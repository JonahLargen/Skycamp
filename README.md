# Skycamp

Skycamp is a project management application in the style of Basecamp, built on .NET 10 with a FastEndpoints API, a Blazor Server web app and .NET Aspire.

[![CI](https://github.com/JonahLargen/Skycamp/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/JonahLargen/Skycamp/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

![Project board](docs/images/board.png)

More screenshots are in the [gallery](docs/gallery.md).

## Features

- Workspaces and projects with Owner, Admin, Member and Viewer roles
- Projects restricted to their members, or open for everyone in the workspace to join
- Todos with assignees, due dates and notes, as a filtered list or on a board with work in progress limits
- A home page with your own todos of all projects in a workspace, overdue or due within a week
- Comments with a small Markdown subset and mentions
- A live activity feed, boards that follow changes made by others, and stored notifications with per-type preferences
- Due date reminders by the time zone of the assignee
- Conflict handling that shows both versions when two people edit the same project or todo

## Architecture

```mermaid
flowchart LR
    browser[Browser] -->|HTML and circuit| web[Blazor Server web app]
    web -->|HTTP with bearer token| api[API]
    web -->|SignalR| api
    web -->|sessions and keys| redis[(Redis)]
    web -->|sign-in and refresh| idp[Keycloak]
    api -->|signing keys| idp
    api -->|data and outbox| sql[(SQL Server)]
    api -->|cache and SignalR backplane| redis
    api <-->|publish and consume| bus[Service Bus]
    migrations[Migration service] -->|schema| sql
```

The AppHost starts all of this locally. The API process also hosts the outbox publisher and the message consumers. [docs/architecture.md](docs/architecture.md) describes the parts, the authorization model and what happens when one of them fails.

This is the path of a write, from the request to the live feed:

```mermaid
sequenceDiagram
    participant W as Web app
    participant A as API
    participant D as SQL Server
    participant P as Outbox publisher
    participant B as Service Bus
    participant C as Consumers
    W->>A: POST with If-Match or Idempotency-Key
    A->>D: Transaction with the change and the outbox row
    A-->>W: Response
    A->>P: Signal after commit
    P->>D: Claim rows under a lease
    P->>B: Send with the project id as session
    P->>D: Mark as published
    B->>C: Feed, activity and notification subscriptions
    C->>D: Activity or notification with an inbox row
    C-->>W: SignalR push to project members
```

## How it works

**Vertical slices.** Each folder under [Features](src/Skycamp.ApiService/Features) holds one endpoint with its message, validator and handler. [Architecture tests](tests/Skycamp.ArchitectureTests/FeatureSliceTests.cs) keep slices from referencing each other. [ADR 1](docs/adr/0001-vertical-slices.md)

**Command pipeline.** Commands run through telemetry, validation, a transaction and idempotency. Queries run on a context that [rejects writes](src/Skycamp.ApiService/Data/ReadOnlyInterceptor.cs). The order is set in [EndpointExtensions](src/Skycamp.ApiService/Configuration/EndpointExtensions.cs).

**Outbox and ordered delivery.** Events are stored with the change and sent by an [outbox publisher](src/Skycamp.ApiService/Messaging/Outbox/OutboxPublisher.cs) that leases rows and keeps the order within a project. Delivery is at least once, and an inbox makes the activity and notification consumers idempotent. [ADR 2](docs/adr/0002-outbox-and-service-bus-sessions.md), [details and replay runbook](docs/messaging.md)

**Query cache.** A [two-level cache](src/Skycamp.ApiService/Common/Caching/QueryCache.cs) uses a random generation token per tag in its keys. Replacing a token invalidates on every replica, including entries that a slow reader stores afterwards. Access is checked against SQL on each request. [ADR 3](docs/adr/0003-query-caching-with-generation-tokens.md), [details](docs/caching.md)

**Concurrency and retries over HTTP.** Edits send the version they are based on in `If-Match` and get a 412 when it is outdated ([EntityVersion](src/Skycamp.ApiService/Common/Http/EntityVersion.cs)). Creates accept an `Idempotency-Key` and store the result in the same transaction ([IdempotencyMiddleware](src/Skycamp.ApiService/Common/Cqrs/IdempotencyMiddleware.cs)). [ADR 4](docs/adr/0004-etags-and-idempotency-keys.md)

**Sign-in.** Any OpenID Connect provider that issues JWT access tokens can be configured. Local development uses a [Keycloak realm](src/Skycamp.AppHost/Keycloak/skycamp-realm.json) from the repository. [ADR 5](docs/adr/0005-keycloak-for-local-identity.md)

**Tokens in Blazor Server.** The cookie holds a session key, and the tokens stay in Redis, encrypted. [UserTokenService](src/Skycamp.Web/Authentication/UserTokenService.cs) refreshes them under a lock because refresh tokens are single use. [ADR 6](docs/adr/0006-blazor-server-token-handling.md)

**Board order.** Cards have a [rank string](src/Skycamp.ApiService/Common/Boards/Rank.cs), so a move normally updates one row. [ADR 7](docs/adr/0007-rank-ordering-for-boards.md)

## Run locally

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and Docker.

```bash
git clone https://github.com/JonahLargen/Skycamp.git
cd Skycamp
dotnet dev-certs https --trust
dotnet run --project src/Skycamp.AppHost
```

Without a development certificate, skip the third line and add `--launch-profile http` to the last one. The first start pulls the container images. The console prints a login link for the Aspire dashboard, which shows when each resource is ready.

| | Default profile | `http` profile |
|---|---|---|
| Web app | https://localhost:7128 | http://localhost:5230 |
| API | https://localhost:7535 | http://localhost:5495 |
| Aspire dashboard | https://localhost:17267 | http://localhost:15064 |

Swagger UI is at `/swagger` on the API and the Hangfire dashboard at `/hangfire`. These users exist in the local realm only:

| User | Password | Sees |
|---|---|---|
| `alice` | `alice-dev-password` | Product Studio, Facilities |
| `bob` | `bob-dev-password` | Product Studio |
| `carol` | `carol-dev-password` | Product Studio, Facilities |
| `admin` | `admin-dev-password` | No workspace, but the Hangfire dashboard |

The migration service applies the schema and adds sample data: two workspaces with eight projects, their boards, todos and activity. Generated passwords are kept in the AppHost user secrets, and SQL Server and Redis use Docker volumes. Append `-- --PersistData=false` to the run command to start without the volumes.

## Tests

```bash
dotnet test --solution Skycamp.slnx --filter-not-trait Category=EndToEnd
dotnet test --project tests/Skycamp.EndToEndTests
```

The first command needs Docker. The second starts the whole application on throwaway containers and needs Google Chrome as well. [docs/testing.md](docs/testing.md) lists what each project covers.

## Project layout

| Path | Content |
|---|---|
| `src/Skycamp.AppHost` | Aspire model of the local environment |
| `src/Skycamp.ApiService` | API, jobs, outbox publisher, consumers, EF Core model and migrations |
| `src/Skycamp.Web` | Blazor Server web app |
| `src/Skycamp.Contracts` | Integration events and feed messages |
| `src/Skycamp.MigrationService` | Applies migrations and seeds development data |
| `src/Skycamp.ServiceDefaults` | Logging, telemetry, health endpoints, HTTP resilience |
| `tests` | One project per kind of test |
| `docs` | [Architecture](docs/architecture.md), [messaging](docs/messaging.md), [caching](docs/caching.md), [testing](docs/testing.md), [operations](docs/operations.md), [decisions](docs/adr) |

## Known limitations

- There is no deployment. The AppHost uses the Service Bus emulator and Keycloak in development mode.
- The web app depends on Redis for sessions. Without Redis nobody can use it, while the API continues.
- Rate limits count per API replica.
- The home page and the feed page load recent activity with one request per project, for at most the 12 projects that changed last.
- The web app reads the listings of workspaces and projects to the end, so many projects mean several requests per page.
- Adding, editing and reordering board columns, changing project details and adding or removing members raise no events. Others see those changes on the next load.
- Dead lettered messages have to be [replayed by hand](docs/messaging.md#replay). There is no tool for it in the application.
- Notifications appear in the application only. There is no email, and there are no attachments.

## License

[MIT](LICENSE). See [CONTRIBUTING.md](CONTRIBUTING.md) and [SECURITY.md](SECURITY.md).
