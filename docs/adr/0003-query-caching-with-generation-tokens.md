# 3. Query caching with generation tokens

## Context

Boards and member lists are read often and are the same for every member. A cache in memory and Redis has to be invalidated on every replica, and a slow reader must not put old data back after an invalidation. Removing someone's access has to take effect at once.

## Decision

Cache keys contain a random token per tag, which is stored in Redis. Invalidation replaces the token after the commit. Entries under the old token can no longer be found, whoever stored them and whenever.

Access is never cached. Handlers check it against SQL and share the payload between callers.

Tags come from the tracked changes of a save, through an EF Core interceptor, so handlers do not invalidate by hand.

## Consequences

- A hit costs a read of the tokens from Redis and the access check in SQL.
- Entries that were invalidated stay in memory and Redis until they expire.
- Set-based statements bypass the tracking and need a tracked change with the same tag.
- Without Redis the API reads from SQL, with a timeout and a circuit breaker that bound the delay.
- An invalidation is lost when Redis is unreachable and the process ends before it retries. The entry then lives for up to its five minutes and jitter.
