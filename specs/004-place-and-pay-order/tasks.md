# Tasks: Place and Pay for an Order

**Input**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md), [contracts/](./contracts/)

**Tests**: Required by the constitution (Principle III). In each phase, write the tests first.

**Format**: `[ID] [P?] [Story] Description`. `[P]` means different files and no unfinished dependency.

## Phase 1: Setup

- [X] T001 Add `RabbitMQ.Client` 7.3.1 and `Testcontainers.RabbitMq` 4.17.0 to `backend/Directory.Packages.props`
- [X] T002 Create the library `backend/src/Methy.Messaging/Methy.Messaging.csproj` and add it to `backend/Methy.slnx`, referenced by Catalog, Ordering and Payment, with their Dockerfiles copying it
- [X] T003 [P] Create the test projects `backend/tests/Methy.Messaging.IntegrationTests`, `Methy.Services.Ordering.IntegrationTests`, `Methy.Services.Payment.IntegrationTests` and `Methy.Saga.IntegrationTests` (aliased references to both services, R13) and add them to `backend/Methy.slnx`
- [X] T004 [P] Copy the contracts into `api/`: `ordering-service.openapi.yml` (keeping `/api/v1/me` and `/health`), the administration paths into `catalog-service.openapi.yml`, `messaging.asyncapi.yml`, and the basket, order and administration paths into `gateway.openapi.yml` with a new minor version

## Phase 2: Foundational

**Purpose**: Reliable messaging, the three databases and Ordering's menu copy. No story can start before this.

### Messaging (R2 to R5, R12)

- [X] T005 [P] Write the message records named in `contracts/messaging.asyncapi.yml`, with their exchange and routing key, in `backend/src/Methy.Messaging/Contracts/`
- [X] T006 Write tests with real SQL Server and RabbitMQ in `backend/tests/Methy.Messaging.IntegrationTests/`: an outbox row is published and marked sent; it stays unsent while the broker is down or no queue takes it; a sensitive body is cleared; a repeated message is handled once; a failing or early message is retried and then dead-lettered; an unreadable one is dead-lettered at once; dead letters can be replayed; a message that breaks the rules under "Input rules" in `data-model.md` is dead-lettered at once
- [X] T007 Implement `OutboxMessage`, `InboxMessage`, their EF configuration (`data-model.md` `OutboxMessages.Sequence`, `InboxMessages.MessageId`) and `AddToOutbox` in `backend/src/Methy.Messaging/Store/`
- [X] T008 Implement the connection, the topology of R2 and the retry and dead-letter queues in `backend/src/Methy.Messaging/Rabbit/`
- [X] T009 Implement the outbox publisher worker of R3 in `backend/src/Methy.Messaging/Publishing/`
- [X] T010 Implement the consumer worker, handler registration, inbox check, retry and dead-letter steps of R4 and R5 in `backend/src/Methy.Messaging/Consuming/`, including validation of every message before its handler runs (`data-model.md`, "Input rules")
- [X] T011 Add the replay command, broker readiness check, trace propagation and counters of R12 in `backend/src/Methy.Messaging/`, and register the trace source in `backend/src/Methy.Shared/ObservabilityExtensions.cs`

### Databases (R10)

- [X] T012 [P] Add `methy_ordering` and `methy_payment` with their logins, and write access for `methy_catalog`, to `infra/docker/sql/init.sql`
- [X] T013 Add `Version` (`data-model.md` `Restaurants.Version`, `MenuItems.Version`) as a concurrency token and the outbox to `backend/src/Methy.Services.Catalog/Data/`, with a migration
- [X] T014 Create `OrderingDbContext`, entities and configurations for every table in `data-model.md` under Ordering, with the initial migration, in `backend/src/Methy.Services.Ordering/Data/`, enforcing `BasketLines.Quantity`, `Orders.Status`, `Orders.CancellationReason`, `Orders.IdempotencyKey` (unique per customer), `Orders.RowVersion` and `Baskets.RowVersion`, and add a migrate stage to its Dockerfile; add a database readiness check in `Program.cs`
- [X] T015 [P] Create `PaymentDbContext`, entities and configurations for `data-model.md` `Payments.Status`, `Payments.RowVersion` and `ProviderAuthorisations.IdempotencyKey`, with the initial migration, in `backend/src/Methy.Services.Payment/Data/`, and add a migrate stage to its Dockerfile; add a database readiness check in `Program.cs`
- [X] T016 Add `ordering-migrate`, `payment-migrate` and `catalog-republish` steps, the new passwords, connection strings, broker and token settings to `infra/docker/docker-compose.yml`, `docker-compose.override.yml`, `.env.example` and the services' `appsettings*.json`

### Menu copy (R8, FR-022, FR-023)

- [X] T017 Write tests in `backend/tests/Methy.Services.Catalog.IntegrationTests/RepublishTests.cs` (every restaurant and item is queued, inactive ones included) and `backend/tests/Methy.Services.Ordering.IntegrationTests/MenuCopyTests.cs` (applied, older version ignored, same version repairs, items before their restaurant)
- [X] T018 Implement the snapshot publisher and `--republish` in `backend/src/Methy.Services.Catalog/Publishing/` and `Program.cs`
- [X] T019 Implement the `RestaurantChanged` and `MenuChanged` handlers in `backend/src/Methy.Services.Ordering/MenuCopy/` and wire messaging in Ordering's `Program.cs`, with validation rules for both messages

**Checkpoint**: after `docker compose up`, Ordering holds a copy of all 50 restaurants' menus

## Phase 3: User Story 1 - Build a basket (P1) MVP

**Goal**: A customer keeps a basket between visits.

**Independent Test**: Add, change and remove items, sign in from another browser and find the same basket.

- [X] T020 [P] [US1] Write `backend/tests/Methy.Services.Ordering.IntegrationTests/BasketTests.cs` against `contracts/ordering-service.openapi.yml`: add, change, remove, limits, other restaurant with and without replace, unavailable and unknown items, closed restaurant allowed, another customer's basket unseen, wrong role refused, an item removed from the menu
- [X] T021 [P] [US1] Write `backend/tests/Methy.Services.Ordering.Tests/BasketRulesTests.cs` and `OpeningHoursTests.cs` without containers
- [X] T022 [US1] Implement the basket rules, the opening-hours rule and the basket endpoints in `backend/src/Methy.Services.Ordering/Baskets/` and `MenuCopy/`, with the customer policy in `Program.cs`
- [X] T023 [US1] Add the basket route to `backend/src/Methy.Gateway/appsettings.json`, with a test in `backend/tests/Methy.Gateway.Tests/OrderingRouteTests.cs`
- [X] T024 [P] [US1] Create `frontend/methy-app/src/app/features/basket/` with models, service, page and specs, as in `contracts/app-pages.md`
- [X] T025 [US1] Add "Add to basket" with the replace question to `frontend/methy-app/src/app/features/restaurants/restaurant.page.*`, and "Basket" to `shared/header/`, with specs

**Checkpoint**: a basket works end to end through the gateway

## Phase 4: User Story 2 - Check out and pay (P2)

**Goal**: A paid order waits for the restaurant.

**Independent Test**: Check out with "Approves" and watch the order reach "Waiting for restaurant".

- [ ] T026 [P] [US2] Write `backend/tests/Methy.Services.Ordering.IntegrationTests/CheckoutTests.cs` and `OrderQueryTests.cs`: 202 with order, outbox command, basket emptied, delivery details remembered and validated, prices kept, list paged newest first, own orders only
- [ ] T027 [P] [US2] Write `backend/tests/Methy.Services.Payment.IntegrationTests/AuthorisationTests.cs`: approved and declined are published, a repeated command holds once, the reference is not logged
- [ ] T028 [P] [US2] Write `backend/tests/Methy.Saga.IntegrationTests/OrderFlowTests.cs`: checkout through Ordering and Payment to `AwaitingRestaurant`
- [ ] T029 [US2] Implement `IPaymentProvider`, the mock provider of R6, the command handlers and the payment worker in `backend/src/Methy.Services.Payment/Provider/` and `Payments/`, and wire `Program.cs`, with validation rules for both commands, including `Payments.Token`
- [ ] T030 [US2] Implement checkout with validation of `data-model.md` `Orders.AddressLine`, `Orders.City`, `Orders.Pincode` and `Orders.Phone`, the order queries and the `PaymentAuthorised` handler in `backend/src/Methy.Services.Ordering/Orders/`, also enforcing `CustomerDetails.AddressLine`, `CustomerDetails.City`, `CustomerDetails.Pincode` and `CustomerDetails.Phone`, with validation rules for the payment messages
- [ ] T031 [US2] Add the order routes to `backend/src/Methy.Gateway/appsettings.json`, extending `OrderingRouteTests.cs`
- [ ] T032 [P] [US2] Create `frontend/methy-app/src/app/features/checkout/` with page and specs
- [ ] T033 [P] [US2] Rebuild `frontend/methy-app/src/app/features/orders/` with the list page, the order page that refreshes itself, and specs
- [ ] T034 [US2] Add the `/basket`, `/checkout` and `/orders/:id` routes with the customer guard to `frontend/methy-app/src/app/app.routes.ts`, with `app.routes.spec.ts`

**Checkpoint**: an order can be placed and followed in the app

## Phase 5: User Story 3 - Never pay a wrong price or order twice (P3)

**Goal**: A changed menu or a repeated checkout never costs the customer.

**Independent Test**: Change a price with a full basket and check out; send one checkout many times.

- [ ] T035 [P] [US3] Write `backend/tests/Methy.Services.Ordering.IntegrationTests/CheckoutRefusalTests.cs`: each `code` of `contracts/ordering-service.openapi.yml`, price details, same key returns the same order, also at once, other request with the key gets 422
- [ ] T036 [P] [US3] Write `backend/tests/Methy.Services.Catalog.IntegrationTests/AdminTests.cs`: each request of `contracts/catalog-admin.openapi.yml`, validation, 401, 403, 404, version raised and message queued
- [ ] T037 [US3] Implement the refusals and the `Orders.IdempotencyKey` and `Orders.RequestHash` rule of R7 in `backend/src/Methy.Services.Ordering/Orders/`
- [ ] T038 [US3] Implement the administration endpoints with token checks in `backend/src/Methy.Services.Catalog/Administration/` and `Program.cs`, and add the gateway route and test
- [ ] T039 [US3] Show each refusal, old and new prices and the confirm step in `frontend/methy-app/src/app/features/checkout/`, keeping one idempotency key per request body, with specs

**Checkpoint**: wrong prices and double orders are impossible

## Phase 6: User Story 4 - A payment that fails or goes unanswered ends cleanly (P4)

**Goal**: Every waiting order ends, and no money stays held.

**Independent Test**: Use "Declines", "Answers late" and "Never answers" and move the clock past each limit.

- [ ] T040 [P] [US4] Write `backend/tests/Methy.Services.Ordering.Tests/OrderStateTests.cs` for every cell of the event table in `data-model.md`
- [ ] T041 [P] [US4] Write `backend/tests/Methy.Services.Ordering.IntegrationTests/DeadlineTests.cs` with `FakeTimeProvider`: both limits, void command, basket restored only when empty
- [ ] T042 [P] [US4] Write `backend/tests/Methy.Services.Payment.IntegrationTests/VoidAndTimeoutTests.cs`: late and missing answers, void before, during and after authorisation, expiry before the first try, a failing release ending in `Payments.NeedsAttention`
- [ ] T043 [US4] Implement the order state rules, cancellation with basket restore, the decline and voided handlers and the deadline worker of R9 in `backend/src/Methy.Services.Ordering/Orders/`; make both limits configurable and count orders by status
- [ ] T044 [US4] Implement void, retry, expiry and release failure (`Payments.VoidAttempts`, `Payments.ExpiresAt`, `Payments.NextAttemptAt`) in `backend/src/Methy.Services.Payment/Payments/`; a release request is due at once; count payment results
- [ ] T045 [US4] Show the cancellation reason and released money in `frontend/methy-app/src/app/features/orders/`, with specs

**Checkpoint**: no order waits for ever

## Phase 7: User Story 5 - Orders survive failures (P5)

**Goal**: Nothing is lost or done twice when a part stops.

**Independent Test**: Stop the broker or Payment, place orders, start it again.

- [ ] T046 [US5] Write `backend/tests/Methy.Saga.IntegrationTests/FailureTests.cs`: checkout while the broker is down, Payment started later, every message delivered twice, two copies of each service, Ordering restarted with orders waiting
- [ ] T047 [US5] Make every case in T046 pass, changing `backend/src/Methy.Messaging/` or the services, without weakening a test

**Checkpoint**: the failure tests pass

## Phase 8: Polish and Cross-Cutting Concerns

- [ ] T048 [P] Add the new pages and states to `e2e/Tests/AccessibilityTests.cs`
- [ ] T049 [P] Write `e2e/Tests/OrderingTests.cs` for the main scenarios of Stories 1 to 4 against the local stack, asserting that an approved order waits for the restaurant within 5 seconds and a changed price is enforced within 10
- [ ] T050 [P] Update `README.md`, `CONTRIBUTING.md`, `api/README.md`, `docs/architecture/folder-structure.md`, `target-architecture.md`, `flows/README.md`, the feature `README.md` files and `postman/methy-ordering.postman_collection.json`
- [ ] T051 Run formatting, lint, all backend and frontend tests and check coverage is at least 70%
- [ ] T052 Start the local stack from empty, follow [quickstart.md](./quickstart.md), run the end-to-end tests and record the results in `specs/004-place-and-pay-order/quickstart.md`

## Dependencies and Execution Order

```mermaid
flowchart LR
  S[Setup] --> F[Foundational] --> US1 --> US2 --> US3
  US2 --> US4 --> US5 --> P[Polish]
  US3 --> P
```

Unlike a set of separate screens, these stories build on each other: checkout needs a basket, and the
failure cases need checkout. Each phase still ends in something that can be run and checked.

## Parallel Examples

- Foundational: T005, T012 and T015 touch different projects.
- US1: the backend (T020 to T023) and the app (T024) can be written side by side from the contract.
- US2: T027, T029 (Payment) and T030 (Ordering) meet only at the messages.

## Implementation Strategy

The MVP is Setup, Foundational and Story 1: a basket priced from the menu copy, which proves messaging
end to end. Then each story in order, with the tests green and a commit after each phase.
