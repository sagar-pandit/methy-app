# ADR-003: Messaging with outbox and inbox

**Status**: Accepted (2026-12-22)

## Context

Services must stay usable when another service is down. Saving to a database and publishing a
message cannot be done atomically.

## Decision

- Services communicate only through RabbitMQ: commands (one receiver) and events (many).
- Use `RabbitMQ.Client` with our own outbox, inbox and dead-letter queues.
- Outbox workers lock claimed rows and publish persistent messages with the mandatory flag and
  publisher confirms. Queues are durable and declared before publishing.
- A message that arrives before it can apply is retried after a delay, not dropped.

## Alternatives

- **Direct REST or gRPC calls**: simpler, but couples availability.
- **MassTransit**: [v9 is commercial](https://masstransit.io/introduction/v9-announcement), and
  official v8 maintenance runs only through about the end of 2026. Writing the pattern also teaches
  more.

## Consequences

- More code to write and test.
- Delivery is at least once, so every consumer must be idempotent.
- Every message type needs at least one queue, or its outbox row is never marked as sent.
- Copied data can be briefly out of date and must be rebuildable.
