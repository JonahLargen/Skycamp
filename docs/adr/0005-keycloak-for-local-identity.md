# 5. Keycloak for local identity

## Context

A hosted identity tenant needs an account, secrets on every machine and a network connection. Neither a fresh clone nor CI can sign in without them.

## Decision

The AppHost runs Keycloak in a container and imports [a realm](../../src/Skycamp.AppHost/Keycloak/skycamp-realm.json) with the clients and development users. The realm has no volume, so the file is the only source. Client secrets are generated and passed in as environment variables.

The applications use standard OpenID Connect and JWT bearer authentication and contain nothing specific to Keycloak. The authority, the audience, the clients and the role claim are settings.

## Consequences

- A clone runs without accounts, and the browser tests cover real sign-in.
- The realm enables single-use refresh tokens and five minute access tokens, so token rotation is exercised locally.
- Changes made in the Keycloak console are lost when the container is recreated.
- Keycloak runs in development mode over HTTP. Another provider has to be configured for any other environment.
- The port is fixed, except in runs without volumes, because the issuer contains it and stored sessions refer to it.
