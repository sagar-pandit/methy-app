# ADR-006: Live updates and driver location

**Status**: Accepted (2026-12-22)

## Context

Customers and restaurants need live order status. Driver location updates reach about 4,800/s at
peak, far more than order traffic.

## Decision

- SignalR over WebSockets only, with negotiation skipped.
- Notification hosts the order hub; Delivery hosts the location hub.
- A Redis backplane, separate from session Redis.
- Latest location in Redis, occasional points in SQL Server, nothing through RabbitMQ.
- Drivers are simulated.

## Alternatives

- **Polling**: simpler, but heavy at this load.
- **Fallback transports**: need sticky sessions when scaled out.
- **One hub service for everything**: mixes order updates with high-volume location traffic.

## Consequences

- Clients without WebSockets get no live updates.
- Messages can be missed, so clients reload state after reconnecting.
- If the load target becomes 1,000 orders per minute, location tracking should be its own service.
