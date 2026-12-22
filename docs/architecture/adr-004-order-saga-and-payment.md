# ADR-004: Order saga and payment flow

**Status**: Accepted (2026-12-22)

## Context

An order spans payment, the restaurant and a driver. Any of them can reject, fail or stay silent.

## Decision

- Ordering runs the saga and is the only service that changes order state.
- Authorise at checkout, capture when the restaurant accepts, and start preparation only after
  capture succeeds.
- Every waiting state has a [deadline](target-architecture.md#deadlines), stored in the database, not
  in memory.
- The payment token is sent only to Payment, in an `AuthorisePayment` command.
- A restaurant that cannot complete an accepted order cancels it, and the customer is refunded.
- A driver may pick up before the order is marked ready.
- A payment timeout means "unknown", never "failed".

## Alternatives

- **Choreography** (each service reacts on its own): the workflow is spread out and hard to follow.
- **Workflow engine** such as Cadence: heavier than this project needs.
- **Capture at checkout**: every restaurant rejection becomes a refund.

## Consequences

- Every waiting state needs a timeout that cancels the order or alerts an admin.
- The driver search starts after capture, so food may be cooked with no driver available.

The states are in [target-architecture.md](target-architecture.md#order-states).
