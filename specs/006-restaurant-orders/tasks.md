# Tasks: Restaurant Order Handling

**Input**: Design documents from `specs/006-restaurant-orders/`

Tests are required (constitution III). Write each story's tests first. `[P]` means it can run alongside its neighbours.

## Phase 1: Contracts

Constitution IV: written before the code.

- [X] T001 Add the staff paths from contracts/ordering-service.openapi.yml and the new status and reason values to `api/ordering-service.openapi.yml` (0.5.0)
- [X] T002 [P] Add the admin staff paths from contracts/catalog-service.openapi.yml and the `staff` count in the republish response to `api/catalog-service.openapi.yml` (0.5.0)
- [X] T003 [P] Add the six messages of contracts/changes.md to `api/messaging.asyncapi.yml` (0.3.0)
- [X] T004 Add the staff and admin staff paths and new values to `api/gateway.openapi.yml` (0.7.0), then run Spectral on `api/`

## Phase 2: Foundational

Blocks every story: messages, queues, staff copy and access, new order fields.

- [X] T005 [P] Add `StaffChanged` in `backend/src/Methi.Messaging/Contracts/StaffMessages.cs`, `CapturePayment`, `PaymentCaptured`, `CaptureFailed` in `backend/src/Methi.Messaging/Contracts/PaymentMessages.cs`, and `OrderConfirmed`, `OrderReady` in `backend/src/Methi.Messaging/Contracts/OrderMessages.cs`, validated as contracts/changes.md says
- [X] T006 Bind the new routes in `backend/src/Methi.Messaging/Rabbit/Topology.cs` (research.md R8); test in `backend/tests/Methi.Messaging.IntegrationTests/OutboxTests.cs` that each new message can be published
- [X] T007 Add `StaffCopy` (data-model.md `StaffCopy.UserId`, `StaffCopy.RestaurantId`, `StaffCopy.IsActive`, `StaffCopy.Version`) in `backend/src/Methi.Services.Ordering/StaffOrders/StaffCopy.cs` with its configuration in `backend/src/Methi.Services.Ordering/Data/`
- [X] T008 Add the `StaffChanged` handler in `backend/src/Methi.Services.Ordering/StaffOrders/StaffChangedHandler.cs` and register it in `backend/src/Methi.Services.Ordering/Program.cs`; test older, same and newer versions in `backend/tests/Methi.Services.Ordering.IntegrationTests/StaffCopyTests.cs`
- [X] T009 Add data-model.md `Orders.Status`, `Orders.CancellationReason`, `Orders.ReachedRestaurantAt`, `Orders.AcceptedAt`, `Orders.ReadyAt` in `backend/src/Methi.Services.Ordering/Orders/Order.cs` with the transitions of data-model.md and an `Expire` that switches on the state (R6); tests in `backend/tests/Methi.Services.Ordering.Tests/OrderStateTests.cs`; add `CaptureTimeLimit` (5 minutes) to `Orders/OrderingOptions.cs`
- [X] T010 Add the EF migration for `StaffCopy` and the order fields and index under `backend/src/Methi.Services.Ordering/Data/Migrations/`, backfilling `ReachedRestaurantAt` (R9); upgrade test in `backend/tests/Methi.Services.Ordering.IntegrationTests/OrderMigrationTests.cs`
- [X] T011 Add the `restaurant-staff` policy and the lookup of the caller's restaurant (R2) in `backend/src/Methi.Services.Ordering/StaffOrders/StaffAccess.cs`; add the gateway route `/api/v1/staff/{**rest}` in `backend/src/Methi.Gateway/appsettings.json` with tests in `backend/tests/Methi.Gateway.Tests/OrderingRouteTests.cs`

## Phase 3: User Story 1, accept a waiting order (P1) 🎯 MVP

**Independent test**: with a staff link put in place by a `StaffChanged` message, list, accept, and see `Preparing` with one capture.

- [X] T012 [US1] Tests for the queue and accept, including 403, 404, repeat accept, accept after the deadline and two accepts at once, in `backend/tests/Methi.Services.Ordering.IntegrationTests/StaffOrderTests.cs`; include an inactive restaurant finishing its orders and an order already waiting when staff are added
- [X] T013 [US1] Tests for capture and a repeated `CapturePayment` in `backend/tests/Methi.Services.Payment.IntegrationTests/CaptureTests.cs`
- [X] T014 [US1] Add the staff list and detail endpoints and views, without address or phone, in `backend/src/Methi.Services.Ordering/StaffOrders/StaffOrderQueries.cs` and `StaffOrderViews.cs`; map them in `backend/src/Methi.Services.Ordering/Program.cs`
- [X] T015 [US1] Add accept in `backend/src/Methi.Services.Ordering/StaffOrders/AnswerOrder.cs` with the repeat and race rules of R4, sending `CapturePayment`; log and count each answer (FR-021)
- [X] T016 [US1] Add data-model.md `Payments.Status`, `Payments.CaptureRequested`, `Payments.CaptureAttempted`, `Payments.CaptureRefused` in `backend/src/Methi.Services.Payment/Payments/Payment.cs` and `backend/src/Methi.Services.Payment/Data/PaymentConfigurations.cs` with a migration; no release of captured money
- [X] T017 [US1] Add `CaptureAsync` and the new `ProviderStatus` values in `backend/src/Methi.Services.Payment/Provider/`, the `CapturePayment` handler in `backend/src/Methi.Services.Payment/Payments/CommandHandlers.cs` and the capture job in `backend/src/Methi.Services.Payment/Payments/PaymentProcessor.cs` (R5); release only when `VoidRequested`, never block a capture on `ExpiresAt`, and keep capture answers out of `PaymentOutcomes.Apply`, whose default records a release
- [X] T018 [US1] Handle `PaymentCaptured` in `backend/src/Methi.Services.Ordering/Orders/CaptureHandlers.cs`: `Preparing`, publish `OrderConfirmed`, count the metric
- [X] T019 [US1] Show `Capturing` and `Preparing` in `frontend/methi-app/src/app/features/orders/order.models.ts`, with tests in `frontend/methi-app/src/app/features/orders/order.page.spec.ts`
- [X] T020 [US1] Add the accept path to `backend/tests/Methi.Saga.IntegrationTests/OrderFlowTests.cs`

## Phase 4: User Story 2, reject a waiting order (P1)

**Independent test**: reject, see `Cancelled`, the hold released and the basket untouched.

- [X] T021 [US2] Tests for reject, its repeat, reject after accept, accept against reject at once, and the release, in `backend/tests/Methi.Services.Ordering.IntegrationTests/StaffOrderTests.cs`
- [X] T022 [US2] Add reject in `backend/src/Methi.Services.Ordering/StaffOrders/AnswerOrder.cs`; limit basket restore to the reasons of R7 in `backend/src/Methi.Services.Ordering/Orders/Cancellation.cs`; log and count each answer (FR-021)
- [X] T023 [US2] Add the `RestaurantRejected` words in `frontend/methi-app/src/app/features/orders/order.models.ts` and `order.page.html`, with tests in `order.page.spec.ts`

## Phase 5: User Story 3, link staff to a restaurant (P2)

**Independent test**: admin adds a person who then sees orders, removes them and they get 403.

- [X] T024 [US3] Tests for list, add, remove, re-add, 403, 404, 409 and two concurrent adds in `backend/tests/Methi.Services.Catalog.IntegrationTests/StaffAdminTests.cs`, and for republish in `backend/tests/Methi.Services.Catalog.IntegrationTests/RepublishTests.cs`
- [X] T025 [US3] Add `Staff` (data-model.md `Staff.UserId`, `Staff.RestaurantId`, `Staff.Name`, `Staff.IsActive`, `Staff.Version`, `Staff.RowVersion`) in `backend/src/Methi.Services.Catalog/Staffing/Staff.cs`, `backend/src/Methi.Services.Catalog/Data/StaffConfiguration.cs` and a migration
- [X] T026 [US3] Add `backend/src/Methi.Services.Catalog/Administration/ManageStaff.cs`, following `ManageCities.cs`, publishing `StaffChanged`; map it in `Admin.cs`; log and count each link change, without the name (FR-021)
- [X] T027 [US3] Send staff links, inactive ones too, from `backend/src/Methi.Services.Catalog/Publishing/MenuSnapshots.cs` and add the count to `backend/src/Methi.Services.Catalog/Administration/Republish.cs`
- [X] T028 [US3] Give the sample staff user a fixed id in `infra/docker/keycloak/methi-realm.json` and seed its link in `infra/docker/sql/catalog-sample-data.sql` (R12)

## Phase 6: User Story 4, mark food ready (P2)

**Independent test**: mark a `Preparing` order ready and see it for staff and customer.

- [X] T029 [US4] Tests for ready, its repeat and every other state in `backend/tests/Methi.Services.Ordering.IntegrationTests/StaffOrderTests.cs`
- [X] T030 [US4] Add mark ready in `backend/src/Methi.Services.Ordering/StaffOrders/AnswerOrder.cs`, publishing `OrderReady`; log and count it (FR-021)
- [X] T031 [US4] Show `Ready` in `frontend/methi-app/src/app/features/orders/order.models.ts` and stop refreshing a ready order in `frontend/methi-app/src/app/features/orders/order.page.ts`, with tests

## Phase 7: User Story 5, failed or unanswered capture (P3)

**Independent test**: the three capture tokens of R11 give cancelled, late `Preparing`, and `Capturing` with an alert.

- [X] T032 [US5] Tests for refused, late and silent capture and a restart in between in `backend/tests/Methi.Services.Payment.IntegrationTests/CaptureTests.cs`, and for the alert and `CaptureFailed` in `backend/tests/Methi.Services.Ordering.IntegrationTests/DeadlineTests.cs`
- [X] T033 [US5] Add the tokens of R11 to `backend/src/Methi.Services.Payment/Provider/MockPaymentProvider.cs` and `frontend/methi-app/src/app/features/checkout/checkout.page.ts`; publish `CaptureFailed` from `backend/src/Methi.Services.Payment/Payments/PaymentOutcomes.cs`
- [X] T034 [US5] Handle `CaptureFailed` in `backend/src/Methi.Services.Ordering/Orders/CaptureHandlers.cs`: cancel, send `VoidPayment`, restore the basket
- [X] T035 [US5] Alert once for an overdue capture in `backend/src/Methi.Services.Ordering/Orders/Deadlines.cs` and `OrderMetrics.cs` (R6)
- [X] T036 [US5] Add the `PaymentCaptureFailed` words and money text in `frontend/methi-app/src/app/features/orders/order.models.ts` and `order.page.html`, with tests
- [X] T037 [US5] Add capture failure and restart cases to `backend/tests/Methi.Saga.IntegrationTests/FailureTests.cs`

## Phase 8: Polish

- [X] T038 [P] Add accessibility cases for the new states and reasons in `e2e/Tests/AccessibilityTests.Ordering.cs`
- [X] T039 [P] Update `README.md`, `docs/architecture/flows/06-restaurant-capture-and-kitchen.md`, `docs/architecture/target-architecture.md` (build status) and the Postman collection
- [X] T040 Run `quickstart.md` including the upgrade and SC-002 and SC-005 timing, all backend, frontend and E2E tests, both `dotnet format` checks, Spectral, and confirm coverage of 70% or more
  - Done before the merge: backend, frontend and order accessibility tests, format checks, Spectral, coverage (backend 96.7%, frontend 98%). Done on `main` at `f14b1c3`: all 12 quickstart scenarios on the local stack, SC-002 (95th percentile 1.1 s over 20 accepts), SC-005 (under 1 s), 83 E2E tests, all backend tests including the 26 gateway tests with Keycloak, and 190 frontend tests. The certificate and secrets were set up by hand, so `scripts/setup.ps1` was not run

## Dependencies

Contracts, then Foundational, then the stories. US2, US4 and US5 need US1. US3 needs only Foundational, so it can be done alongside US1.

## Parallel work

- After Foundational: US1 (Ordering and Payment) and US3 (Catalog) touch different services.
- Within a story, the Ordering, Payment and frontend tasks touch different files once their messages exist.
- Tasks on `AnswerOrder.cs`, `order.models.ts` and `StaffOrderTests.cs` run one after another.

## Delivery

The MVP is US1 with its foundations. Do not merge it alone: without US5 a failed capture leaves an order in `Capturing`. One pull request for the whole feature.
