# Testing

| Project | Covers | Needs |
|---|---|---|
| [ApiService.Tests](../tests/Skycamp.ApiService.Tests) | Ranks, comment markup, cursors, permissions, event contracts, logging | |
| [ApiService.IntegrationTests](../tests/Skycamp.ApiService.IntegrationTests) | API over HTTP against SQL Server and Redis: access, paging, preconditions, idempotency, caching, boards, operations, outbox schedule | Docker |
| [Messaging.IntegrationTests](../tests/Skycamp.Messaging.IntegrationTests) | Outbox, consumers, feed hub, reminders and data migrations against SQL Server, Redis and the Service Bus emulator | Docker |
| [Web.Tests](../tests/Skycamp.Web.Tests) | Components with bUnit, API client, token refresh, retries, feed reconnects, trusted proxies | |
| [ArchitectureTests](../tests/Skycamp.ArchitectureTests) | Slice isolation, message conventions, cached payloads, use of the time provider | |
| [AppHost.Tests](../tests/Skycamp.AppHost.Tests) | The Aspire model, without starting it | |
| [EndToEndTests](../tests/Skycamp.EndToEndTests) | The whole application in a browser, with axe accessibility checks | Docker, Google Chrome |

## Running

```bash
# Everything except the browser tests
dotnet test --solution Skycamp.slnx --filter-not-trait Category=EndToEnd

# Browser tests
dotnet test --project tests/Skycamp.EndToEndTests

# One class
dotnet test --project tests/Skycamp.ArchitectureTests --filter-class "*FeatureSliceTests"
```

The browser tests start the AppHost with the `http` profile, without volumes and with generated secrets. Traces of failed tests are written to `traces` in the output folder.

## How the integration tests work

- API tests share one SQL Server and one Redis container per run. Respawn clears the tables between tests.
- They replace authentication with a [test handler](../tests/Skycamp.ApiService.IntegrationTests/Infrastructure/TestAuthHandler.cs) and the Service Bus client with a [fake](../tests/Skycamp.ApiService.IntegrationTests/Infrastructure/FakeServiceBusClient.cs). The background services of the API and Hangfire are removed.
- [SaveInterference](../tests/Skycamp.ApiService.IntegrationTests/Infrastructure/SaveInterference.cs) runs a statement between a handler's reads and its save, which stands in for a competing request.
- The [endpoint catalog](../tests/Skycamp.ApiService.IntegrationTests/Infrastructure/EndpointCatalog.cs) lists every endpoint with its access rule. A test fails when an endpoint is missing from it.

## Changing the OpenAPI document

A test in [OperationsTests](../tests/Skycamp.ApiService.IntegrationTests/OperationsTests.cs) compares the API with the committed document. To accept a change of the contract, run the test with `SKYCAMP_UPDATE_OPENAPI=1`.

## CI

[ci.yml](../.github/workflows/ci.yml) restores in locked mode, checks the format, builds, checks for pending model changes and runs the tests with coverage. The browser tests run in a job of their own. [codeql.yml](../.github/workflows/codeql.yml) analyzes C#, JavaScript and the workflows.
