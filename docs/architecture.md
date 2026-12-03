# Architecture

## Components

| Component | Role |
|---|---|
| [Web app](../src/Skycamp.Web/Program.cs) | Blazor Server. Holds the sign-in session and calls the API with the user's access token. Has no database. |
| [API](../src/Skycamp.ApiService/Program.cs) | Owns all data. Also runs the Hangfire server, the outbox publisher and the Service Bus consumers. |
| [Migration service](../src/Skycamp.MigrationService/Program.cs) | Applies EF Core migrations, seeds sample data in Development and exits. In the AppHost the API waits for it. |
| [Contracts](../src/Skycamp.Contracts) | Integration events and feed messages, shared by the API and the web app. |
| SQL Server | Application data, outbox, inbox, idempotency records, data protection keys of the API, Hangfire storage. |
| Redis | Query cache, cache generations, SignalR backplane, web sessions, data protection keys of the web app. |
| Service Bus | One topic, `outbox`, with a session-enabled subscription per consumer. |
| Keycloak | Identity provider for local development. |

The [AppHost](../src/Skycamp.AppHost/AppHost.cs) defines the local environment. [AppModelTests](../tests/Skycamp.AppHost.Tests/AppModelTests.cs) check the references, the start order and that container images are pinned.

## Request pipeline

The middleware order is in [Program.cs](../src/Skycamp.ApiService/Program.cs): trusted proxies, security headers, compression, exception handler, status code pages, request timeouts, authentication, rate limiter, authorization, endpoints. The rate limiter comes after authentication because it counts per user.

An endpoint maps the request to a message and sends it over the FastEndpoints command bus. The [middleware](../src/Skycamp.ApiService/Configuration/EndpointExtensions.cs) around each handler runs in this order:

1. Telemetry starts a span, records the duration and logs the outcome. Payloads are logged at Debug only, and fields marked `[LogMasked]` are masked.
2. Validation runs the FluentValidation validators of the message.
3. For queries, the read-only step turns off change tracking and sets a flag that makes the [interceptor](../src/Skycamp.ApiService/Data/ReadOnlyInterceptor.cs) reject `SaveChanges` and non-query commands.
4. For commands, a transaction is opened inside the retrying execution strategy. A transient failure runs the command again from a cleared change tracker. If the commit itself fails, the outcome is unknown and the command is not repeated.
5. For commands with an idempotency key, the stored result is replayed, or the new result is stored with the changes.

Handlers check access, change entities and add events to the outbox in the same transaction.

Errors are [problem details](../src/Skycamp.ApiService/Common/Errors/Problems.cs) with a stable `code` and a `traceId`. [GlobalExceptionHandler](../src/Skycamp.ApiService/Common/Errors/GlobalExceptionHandler.cs) maps domain errors to statuses. Unexpected exceptions become a 500 without details.

Todos, projects, workspaces, comments, activities and notifications are paged by keyset. [Cursors](../src/Skycamp.ApiService/Common/Paging/CursorProtector.cs) are encrypted and bound to the list and its filters. The web app follows them to the end for workspaces, projects, comments and the todos on the home page, and loads further pages of the other listings on request.

The OpenAPI document is committed as [v1.json](../src/Skycamp.ApiService/openapi/v1.json), and a test fails when the API differs from it.

## Authorization model

The API validates JWT access tokens and finds the user by the `sub` claim. Subjects that differ in case are different users. The web app creates or updates the user in the API on each sign-in, with a client credentials token. Syncing a user and reading one by id require the `user-sync` role, which only the service client has in the local realm.

Users have a role in each workspace and, separately, in each project. [PermissionPolicy](../src/Skycamp.ApiService/Common/Security/PermissionPolicy.cs) maps roles to permissions:

| Permission | Viewer | Member | Admin, Owner |
|---|---|---|---|
| View | yes | yes | yes |
| Create projects (workspace) | | yes | yes |
| Edit todos, comment (project) | | yes | yes |
| Edit, delete, manage members | | | yes |
| Manage board columns, moderate comments (project) | | | yes |

Admins cannot add, change or remove Owners. Every workspace and project keeps at least one Owner. [Membership changes](../src/Skycamp.ApiService/Data/ProjectManagement/MembershipLock.cs) lock the workspace or project row, so two Owners who leave at the same time cannot both succeed.

[AccessGuard](../src/Skycamp.ApiService/Common/Security/AccessGuard.cs) reads the membership from SQL on each request:

- Someone who cannot see a resource gets the same 404 as for one that does not exist.
- Someone who can see it without the permission gets a 403.
- A project is visible to its members. An all-access project is also visible to the workspace, whose members can join it.
- A workspace role grants nothing inside a project. A workspace Owner who is a Viewer of a project can only read there.
- A workspace is deleted only by someone who can see all of its projects.

[EndpointAccessTests](../tests/Skycamp.ApiService.IntegrationTests/EndpointAccessTests.cs) compare every endpoint with the access its catalog entry states, and fail when an endpoint has no entry.

The [feed hub](../src/Skycamp.ApiService/Hubs/FeedHub.cs) checks membership when a connection joins a group. Groups are per user, and recipients are resolved again for each event, so a removed member gets nothing more on an open connection. Connections close when their token expires.

The Hangfire dashboard requires the `Admin` role, from a bearer token or from a sign-in whose cookie is limited to the dashboard path.

## Data

The EF Core model is in [Data](../src/Skycamp.ApiService/Data). Its schemas are `projectmgmt`, `messaging` and `notifications`. ASP.NET Core Identity uses the default schema and Hangfire one of its own.

- Entities that are edited under a precondition have a `rowversion`, which is also the version that clients see.
- A todo references its column by project id and column id together, so it cannot be in a column of another project.
- Each board has one done column. A filtered unique index rules out a second one. Being in that column is what completes a todo.
- [Project deletion](../src/Skycamp.ApiService/Data/ProjectManagement/ProjectDeletion.cs) locks the project row and removes todos, columns and members with set-based statements. A concurrent insert fails on its foreign key.
- Deleting a project raises `project.deleted` with the ids of its members, because they can no longer be looked up when the event is processed. Its activities go with it, so the event only reaches the live feed.
- Notifications have no foreign keys to projects or todos and keep the names they were created with.

Operations that choose a place on a board lock the row of the done column first, which serializes them per project.

## Failure modes

| Failure | Effect |
|---|---|
| SQL Server down | API requests fail and `/health` is unhealthy. Transient errors are retried. `/alive` stays healthy. |
| Redis down, API | Cached queries read from SQL, see [caching](caching.md). Live pushes are dropped. `/health` is degraded. |
| Redis down, web app | Sessions cannot be read, so the web app does not work for signed-in users. |
| Service Bus down | Requests succeed. Events wait in the outbox and are retried without limit. `/health` is degraded. |
| Consumer throws | The message is retried up to the delivery count and then dead lettered, see [messaging](messaging.md). |
| Push to SignalR fails | The push is dropped and logged. Stored activities and notifications are unaffected. |
| Identity provider down | Existing access tokens work until they expire. New sign-ins and refreshes fail. Open sessions are kept. |
| API replica dies while publishing | The leased outbox rows become available after the lease and are sent again. |
| API unreachable from the web app | Pages show an error. Feed connections retry without limit, up to 30 seconds apart, and load what they missed. |
| API stops | Readiness fails first, and the process keeps serving for `Operations:ShutdownDelay`. |
