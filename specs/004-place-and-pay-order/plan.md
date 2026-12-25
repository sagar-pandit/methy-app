# Implementation Plan: Place and Pay for an Order

**Branch**: `feature/004-place-and-pay-order` | **Date**: 2026-12-26 | **Spec**: [spec.md](./spec.md)

## Summary

A customer fills a basket, checks out and pays. Ordering stores the basket, the order and a copy of
every menu. Catalog publishes menu changes. Payment holds the money through a mock provider. The
services talk only through RabbitMQ, with our own outbox, inbox, retry and dead-letter queues. Every
waiting order has a time limit, after which it is cancelled and held money is released.

The reasons for each choice are in [research.md](./research.md).

## Technical Context

**Language/Version**: C# on .NET 10, TypeScript 6.0 with Angular 22.3

**Primary Dependencies**: New: `RabbitMQ.Client` 7.3.1, `Testcontainers.RabbitMq` 4.17.0. Existing:
EF Core 10.0.16, YARP 2.3.0, Angular Material 22.3, prometheus-net, OpenTelemetry

**Storage**: SQL Server 2022. New databases `methy_ordering` and `methy_payment`, each with its own
login. `methy_catalog` gains version numbers and an outbox

**Testing**: xUnit v3, Testcontainers (SQL Server, RabbitMQ), TimeProvider.Testing, Vitest,
Playwright with axe

**Target Platform**: Linux containers in Docker Compose, and current desktop and mobile browsers.
Kubernetes is out of scope until [issue #86](https://github.com/sagar-pandit/methy-app/issues/86)

**Project Type**: Web application with microservices

**Performance Goals**: 95% of approved orders reach "waiting for restaurant" within 5 seconds with
one user on the local stack

**Constraints**: Runs locally at no cost. No calls between services. Services must run as several
copies, so workers lock or version the rows they take. Migrations run as their own step

**Scale/Scope**: 3 services changed, 2 new databases, 9 message types, 9 new endpoints, 4 new pages.
The full load target is proven in build step 5

## Constitution Check

_Checked before research and again after the design._

| Principle              | Result | How the plan meets it                                                                             |
| ---------------------- | ------ | ------------------------------------------------------------------------------------------------- |
| I. Learning First      | Pass   | Outbox, inbox, retries and the saga are written by hand, which is what this step is to teach      |
| II. Simplicity         | Pass   | One queue per service, one snapshot-style message per change, the mock provider inside Payment   |
| III. Tests             | Pass   | Unit tests need no services. Integration tests start their own SQL Server and RabbitMQ           |
| IV. Contract-First     | Pass   | OpenAPI and AsyncAPI files come before code. Services exchange only messages                      |
| V. Security by Default | Pass   | Services check the token and ownership themselves. Payment references are never logged            |
| VI. Observable Systems | Pass   | Trace context travels in message headers; metrics for messages, orders and payments; health checks |
| VII. Local-First       | Pass   | RabbitMQ and SQL Server are local containers                                                      |

The result was the same after the design.

## Project Structure

### Documentation (this feature)

```text
specs/004-place-and-pay-order/
├── spec.md
├── plan.md          # This file
├── research.md      # Decisions and reasons
├── data-model.md    # Tables and order and payment states
├── quickstart.md    # How to check the finished feature
├── contracts/       # OpenAPI, AsyncAPI and app pages
├── checklists/
└── tasks.md         # Created by /speckit-tasks
```

### Source Code (repository root)

```text
api/
├── gateway.openapi.yml, ordering-service.openapi.yml, catalog-service.openapi.yml   # Changed
└── messaging.asyncapi.yml                                                           # New

backend/
├── src/
│   ├── Methy.Messaging/            # New: contracts, outbox, inbox, consumers, topology
│   ├── Methy.Services.Catalog/     # Changed: versions, outbox, admin requests, republish
│   ├── Methy.Services.Ordering/    # Changed: MenuCopy/, Baskets/, Orders/, Data/
│   ├── Methy.Services.Payment/     # Changed: Payments/, Provider/, Data/
│   ├── Methy.Shared/               # Changed: traces messaging
│   └── Methy.Gateway/              # Changed: routes only
└── tests/
    ├── Methy.Messaging.IntegrationTests/          # New
    ├── Methy.Services.Ordering.Tests/             # Changed: rules without containers
    ├── Methy.Services.Ordering.IntegrationTests/  # New
    ├── Methy.Services.Payment.Tests/              # Changed
    ├── Methy.Services.Payment.IntegrationTests/   # New
    ├── Methy.Services.Catalog.IntegrationTests/   # Changed
    └── Methy.Saga.IntegrationTests/               # New: Ordering and Payment together

frontend/methy-app/src/app/
├── features/basket/, features/checkout/   # New pages
├── features/orders/                       # Changed: list and one order
├── features/restaurants/                  # Changed: add to basket
└── shared/header/                         # Changed: basket link

e2e/Tests/OrderingTests.cs                 # New
infra/docker/                              # Changed: databases, migrations, republish job
```

**Structure Decision**: Keep the existing layout. Messaging code that three services need goes into
one new library, `Methy.Messaging`, so that the gateway does not take on RabbitMQ and EF Core through
`Methy.Shared`.

## Build Order

1. **Contracts**: add the OpenAPI and AsyncAPI files to `api/`.
2. **Messaging**: outbox, inbox, consumers, retries, dead letters, proven against real containers.
3. **Databases**: entities, migrations, logins and Compose steps for Catalog, Ordering and Payment.
4. **Menu copy**: Catalog publishes, Ordering copies.
5. **Basket**, then **checkout and payment**, then **failures and time limits**, in story order.
6. **App pages**, end-to-end tests and documentation.

## Complexity Tracking

No violations.
