# Caching

[QueryCache](../src/Skycamp.ApiService/Common/Caching/QueryCache.cs) caches payloads that are the same for every caller: workspace members, project members, boards, and the first page of todos without assignee, search or due date filters. `HybridCache` keeps them in memory and in Redis for five minutes, with up to ten percent jitter either way.

A handler checks access against SQL on each request and reads the payload afterwards. The key carries no user. An [architecture test](../tests/Skycamp.ArchitectureTests/FeatureSliceTests.cs) keeps loaders from depending on the caller.

## Keys and generations

```
skycamp:{build}:{query}:{query key}:{token}.{token}
```

`build` is the start of the module version id of the API assembly, because replicas with another build may shape a payload differently. Each query names its [tags](../src/Skycamp.ApiService/Common/Caching/CacheTags.cs), and each tag has a random token in Redis under `skycamp:generation:{tag}`.

| Tag | Replaced when |
|---|---|
| `workspace-members:{id}` | A membership changes or the workspace is deleted |
| `project-members:{id}` | A member is added, removed or gets another role, or the project is deleted |
| `project-todos:{id}` | A todo changes or the project is deleted |
| `project-board:{id}` | A column changes or the project is deleted |
| `user-profiles` | The name, email or avatar of an existing user changes |

Replacing the token makes the old entries unreachable on every replica, including in memory. They are never deleted and expire by themselves. Each lookup reads the tokens from Redis, so a hit costs that and the access check in SQL.

An evicted token is never handed out again, because tokens are random. They expire after a day, which only causes a miss.

## Invalidation

[CacheInvalidationInterceptor](../src/Skycamp.ApiService/Common/Caching/CacheInvalidationInterceptor.cs) collects the tags of tracked changes and replaces their tokens after the commit. A rollback discards them. A commit that reports a failure invalidates, because it may have reached the server.

`ExecuteUpdate`, `ExecuteDelete` and raw SQL are not tracked. Code that uses them on cached tables has to change a tracked entity with the same tag in the transaction, as project deletion and the spreading of board ranks do.

## Stampedes

`HybridCache` shares one load between the requests of a process. A lease in Redis extends that to other replicas. A replica that does not get the lease polls for the entry every 25 ms and loads it itself after `Cache:LoadWait`. The lease expires after `Cache:LoadLease` in case its holder dies.

A load runs in its own service scope, so it can outlive the request that started it.

## Races

A reader that loads old data while a change commits stores it under the token it started with. The change replaces that token, so nobody looks the entry up again.

A replica registers its own invalidations before sending them. Until Redis confirms, reads on that replica that use these tags bypass the cache. [CachingTests](../tests/Skycamp.ApiService.IntegrationTests/CachingTests.cs) cover stale reads and outages.

## Degradation

[RedisGate](../src/Skycamp.ApiService/Common/Caching/RedisGate.cs) limits each operation to `Cache:RedisTimeout` and opens a circuit for `Cache:RedisBreakDuration` when at least half of three or more operations within ten seconds fail.

Without Redis, queries load from SQL and store nothing. Requests of one process still share a load, but only one that began after the last change made by that process. A change made by another replica can be missed for as long as one load takes.

Invalidations that Redis did not confirm are retried every second and once more at shutdown. If the process dies before that, the old entry is served until it expires.
