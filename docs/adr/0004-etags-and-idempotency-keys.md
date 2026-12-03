# 4. ETags and idempotency keys

## Context

Two people can edit the same project or todo, and the later save must not silently discard the earlier one. Clients also retry requests whose response was lost, and a repeated create must not add a second project.

## Decision

Edits of workspaces, projects, todos, columns and comments require `If-Match`, as do todo moves and completions and all deletes except of members. A missing header is answered with 428 and an outdated version with 412. The version is the SQL Server `rowversion`, which EF Core compares again when it saves.

Listings return the version of each entity. The ETag of a project starts with its version and continues with a hash of the response, which includes its members. `If-Match` only looks at the version, so a member change does not block an edit, while `If-None-Match` compares the whole tag.

Creates accept an `Idempotency-Key`. The result is stored in the transaction of the create and replayed for 24 hours. Keys belong to a user. An application lock rejects a second request while the first is running.

The HTTP client of the web app retries reads and requests with a key, and nothing else.

## Consequences

- The web app can show both versions of a conflict, because a save fails before it changes anything.
- Clients have to keep the version of what they show.
- Archiving, member changes and the order of columns need no version. They either state their whole outcome or fail when it no longer applies.
- The same key with another body is answered with 422.
- A failed create stores nothing and can be repeated under the same key.
- Every create with a key writes one more row.
