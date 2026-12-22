# ADR-005: Data ownership

**Status**: Accepted (2026-12-22)

## Context

The scaffold points every service at one `methy` database as `sa`.

## Decision

- One SQL Server locally, with a separate database and login per service.
- A service reads only its own database and gets other data through events.
- Ordering keeps a copy of the menu, opening hours and restaurant address, and charges from it.
- Copied records are versioned. Removals are marked inactive, never deleted.
- Concurrent changes to orders and driver assignments are guarded by `rowversion`.

## Alternatives

- **Shared database**: easy joins, but services cannot change independently.
- **A database server per service**: closer to production, too heavy for one laptop.

## Consequences

- No cross-service joins or foreign keys.
- The shared server is a single point of failure locally.
- A changed price needs the customer to confirm the basket again.
