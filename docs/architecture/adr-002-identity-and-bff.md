# ADR-002: Keycloak and a backend-for-frontend

**Status**: Accepted (2026-12-22)

## Context

The app has customers, restaurant staff, drivers and admins. The Angular scaffold reads a token
from `localStorage`, where any injected script can read it.

## Decision

- Keycloak, run locally, handles registration, login and roles.
- The YARP gateway acts as a BFF: browsers hold only an HTTP-only session cookie.
- The gateway forwards a JWT to services, which validate it and check ownership.
- The driver client is not a browser and sends tokens directly.

## Alternatives

- **Login built into a User service**: teaches JWT internals, but is risky to get right.
- **Angular holds tokens (PKCE only)**: simpler gateway, but tokens are exposed to scripts.

## Consequences

- CSRF protection and a WebSocket origin check are required.
- Gateway replicas need shared session storage and cookie encryption keys.
- Keycloak needs a database, and its login pages are public.
