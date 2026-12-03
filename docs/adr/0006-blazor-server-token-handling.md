# 6. Blazor Server token handling

## Context

The web app calls the API with the access token of the user. A Blazor circuit has no `HttpContext` after the first request and outlives the token. Refresh tokens are single use, and prerendering, the circuit and other tabs can need a new token at the same time. Spending one twice makes the identity provider end the session.

## Decision

The authentication ticket with its tokens is stored in Redis, encrypted with data protection. The cookie holds a random session key, which is also a claim of the principal. A circuit finds its session through that claim.

`UserTokenService` refreshes a minute before expiry, under a lock in Redis. Whoever gets the lock second reads the session again and uses the new token. The refresh cannot be cancelled once it is sent, and it bypasses the HTTP resilience handler, which might send it twice.

The token handler is created in the scope of the component, because handlers of `IHttpClientFactory` live in a scope of their own and are shared between users.

Each circuit checks its session every minute and ends when the session has.

## Consequences

- Tokens never reach the browser.
- The session survives a restart of the web app and works on any replica.
- The web app needs Redis. Losing its data signs everyone out.
- Sessions have an absolute lifetime of eight hours by default. Sliding renewal is off, because it could write back older tokens.
- Signing out on another tab is noticed within a minute.
