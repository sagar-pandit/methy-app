# ADR-001: Service boundaries

**Status**: Accepted (2026-12-22)

## Context

The scaffold has six domain services: User, Restaurant, Order, Payment, Notification and Delivery.
The project exists to practise distributed systems, built by one developer.

## Decision

- Gateway/BFF plus five services: Catalog, Ordering, Payment, Delivery and Notification.
- Restaurant becomes **Catalog**, and Order becomes **Ordering**.
- No User service. Keycloak owns accounts and roles; Ordering owns saved addresses and contacts.
- Kitchen (acceptance, preparation, ready) is a separate module inside Ordering.

## Alternatives

- **Modular monolith**: the better default for a small commercial team. Rejected because it teaches
  less about distributed systems.
- **Separate Kitchen and Consumer services**, as in the FTGO example: rejected for now. Customer
  data is thin here, and a clean Kitchen module can be split out later.

## Consequences

- Fewer services to build and run.
- Ordering is the most critical service and needs the most care.
- If Kitchen grows, it needs its own data and messages before it can be split.
