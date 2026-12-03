# Operations

## Health

Both applications map these in every environment, without authentication. The body is the overall status only.

| Endpoint | Meaning |
|---|---|
| `/alive` | The process responds. No dependency is checked. |
| `/health` | Readiness. All checks run. |

Checks of the API ([OperationsExtensions](../src/Skycamp.ApiService/Configuration/OperationsExtensions.cs), [OutboxMessagingExtensions](../src/Skycamp.ApiService/Messaging/OutboxMessagingExtensions.cs)):

| Check | Failure means | Why |
|---|---|---|
| `sql` | Unhealthy | Nothing works without it |
| `shutdown` | Unhealthy | The process is stopping |
| `redis` | Degraded | Queries fall back to SQL |
| `service-bus` | Degraded | The outbox keeps events |
| `outbox` | Degraded above `Outbox:LagThreshold` | Only the feed, activities and notifications are late. If the backlog cannot be read at all, the check is unhealthy. |

A degraded instance answers 200 and stays in rotation. The web app has the Redis check that Aspire adds.

## Telemetry

Logs go to the console and, when `OTEL_EXPORTER_OTLP_ENDPOINT` is set, to that endpoint together with traces and metrics. `Telemetry:TraceSampleRatio` sets the share of traces that start here. A caller's sampling decision wins.

| Metric | Type | Tags |
|---|---|---|
| `skycamp.message.duration` | Histogram, seconds | `kind`, `name`, `outcome` |
| `skycamp.outbox.published` | Counter | |
| `skycamp.outbox.failed` | Counter | `reason`: `broker` or `message` |
| `skycamp.outbox.dead_lettered` | Counter | `messaging.message.type` |
| `skycamp.outbox.depth` | Gauge | |
| `skycamp.outbox.oldest_age` | Gauge, seconds | |
| `skycamp.consumer.messages` | Counter | `messaging.destination.subscription.name`, `outcome`: `completed`, `failed` or `rejected` |
| `skycamp.cache.requests` | Counter | `query`, `outcome`: `hit`, `miss` or `bypass` |
| `skycamp.cache.lease_waits` | Counter | `query` |
| `skycamp.cache.invalidations` | Counter | `outcome`: `confirmed` or `deferred` |
| `skycamp.cache.load.duration` | Histogram, seconds | `query`, `reason` |

The ASP.NET Core, HTTP client and runtime metrics of OpenTelemetry are exported as well. The two outbox gauges are sampled every `Outbox:MonitorInterval`.

Worth an alert: `skycamp.outbox.oldest_age` above a minute, any `skycamp.outbox.dead_lettered`, consumer messages with the outcome `rejected`, and messages in the dead letter queues.

## Limits

| Limit | Value | Answer |
|---|---|---|
| Requests per user, or per address without one | 200 burst, 20 per second, per replica | 429 with `Retry-After` |
| Request body | 64 KB | 413 |
| Request duration | 30 seconds | 504 |
| Idempotency keys | 1 to 128 visible ASCII characters, kept for 24 hours | 400 |
| Board | 20 columns | 409 |

The feed hub is exempt from the rate limit and from the timeout.

The address is that of the connection, unless `TrustedProxies` is enabled.

## Jobs

| Job | Schedule | Work |
|---|---|---|
| `OutboxPublisherJob` | Every 5 seconds | Publishes pending outbox rows |
| `OutboxCleanupJob` | Hourly | Deletes published outbox rows and inbox rows past retention |
| `IdempotencyCleanupJob` | Hourly | Deletes expired idempotency records |
| `TodoReminderJob` | Every 15 minutes | Reminds assignees of todos due today or tomorrow |
| `NotificationCleanupJob` | Daily | Deletes notifications past retention |

The Hangfire server polls schedules every 5 seconds, because a recurring job cannot run more often than that.

## Configuration

Options are validated at startup. Durations use the format `hh:mm:ss`, with days in front where needed.

| API setting | Default | |
|---|---|---|
| `ConnectionStrings:sqldb`, `:cache`, `:messaging` | required | SQL Server, Redis, Service Bus |
| `Authentication:Authority`, `:Audience` | required | Issuer and audience of access tokens |
| `Authentication:RoleClaimType` | `roles` | Claim that holds `user-sync` and `Admin` |
| `Authentication:RequireHttpsMetadata` | `true` | |
| `DashboardSignIn:ClientId` | none | Public client for the Hangfire dashboard. Without it only bearer tokens open the dashboard. |
| `Outbox:BatchSize` | 100 | Rows per claim |
| `Outbox:MaxBatchesPerRun` | 20 | |
| `Outbox:LeaseDuration` | `00:01:00` | |
| `Outbox:MaxAttempts` | 8 | Rejections before a row is dead lettered |
| `Outbox:BaseRetryDelay`, `:MaxRetryDelay` | `00:00:02`, `00:02:00` | |
| `Outbox:ProcessedRetention`, `:InboxRetention` | `7.00:00:00`, `30.00:00:00` | |
| `Outbox:LagThreshold`, `:MonitorInterval` | `00:01:00`, `00:00:15` | |
| `Cache:RedisTimeout`, `:RedisBreakDuration` | `00:00:00.250`, `00:00:05` | |
| `Cache:LoadWait`, `:LoadLease` | `00:00:02`, `00:00:10` | |
| `Operations:RateLimitBurst`, `:RateLimitPerSecond` | 200, 20 | |
| `Operations:MaxRequestBodySize` | 65536 | Bytes |
| `Operations:RequestTimeout` | `00:00:30` | |
| `Operations:ShutdownDelay` | `00:00:05` | Zero in Development |
| `Operations:ShutdownTimeout` | `00:00:30` | Added to the delay |
| `Comments:EditWindow` | `00:15:00` | |
| `Notifications:ReminderHour` | 8 | Hour of the assignee's day |
| `Notifications:Retention` | `90.00:00:00` | |

| Web app setting | Default | |
|---|---|---|
| `ConnectionStrings:cache` | required | Redis |
| `services:apiservice:https:0` or `:http:0` | required | Address of the API |
| `Authentication:Authority`, `:Audience` | required | |
| `Authentication:ClientId`, `:ClientSecret` | required | Sign-in client |
| `Authentication:ServiceClientId`, `:ServiceClientSecret` | required | Client credentials client with the role `user-sync` |
| `Authentication:LoginProvider` | required | Stored with each login. Changing it detaches existing users. |
| `Authentication:Scope` | `openid profile email` | |
| `Authentication:RequireHttpsMetadata` | `true` | |
| `Authentication:SessionLifetime` | `08:00:00` | Absolute, between 5 minutes and 7 days |

| Both | Default | |
|---|---|---|
| `DataProtection:CertificatePath` | required outside Development | PKCS#12 file that encrypts the data protection keys |
| `DataProtection:CertificatePassword` | none | |
| `DataProtection:PreviousCertificatePath`, `:PreviousCertificatePassword` | none | Old certificate during a rotation |
| `Telemetry:TraceSampleRatio` | 1 | Between 0 and 1 |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | none | |
| `TrustedProxies:Enabled` | `false` | Reads `X-Forwarded-For` and `X-Forwarded-Proto` |
| `TrustedProxies:Addresses`, `:Networks` | none | Addresses, and networks in CIDR notation, whose headers are used. At least one is required when enabled. A network of all addresses is refused. |
| `TrustedProxies:Hops` | 1 | Number of proxies in front of the application, 1 to 10 |

The AppHost reads `PersistData` (default `true`). When it is `false`, SQL Server and Redis have no volumes, Keycloak gets a dynamic port and Redis Insight is left out.

## Running more than one replica

- API replicas share SQL Server, Redis and Service Bus. The SignalR backplane reaches connections on other replicas.
- Each user's rate limit applies per replica.
- Blazor Server circuits live in memory, so the load balancer in front of the web app needs session affinity.
- Redis holds sessions next to the cache. An eviction policy that removes them signs users out.
- Apply migrations with the migration service before starting the new API version.
