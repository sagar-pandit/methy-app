# Research: Restaurant Order Handling

## R1 Staff request paths

- **Decision**: `/api/v1/staff/orders` in Ordering; `/api/v1/admin/restaurants/{restaurantId}/staff`
  in Catalog. The gateway gains one route; the admin route already covers the second.
- **Rationale**: The caller's restaurant comes from their link, never from the request.
- **Rejected**: `/api/v1/restaurant/...`, easily mistaken for the public `/api/v1/restaurants`.

## R2 Who may act

- **Decision**: Policy `restaurant-staff` (token role), then an active row in Ordering's staff copy
  for the token's `sub`. No row: 403. Another restaurant's order: 404.
- **Rationale**: The role alone does not say where someone works. The copy avoids calling Catalog.

## R3 Staff records

- **Decision**: One row per person in Catalog, keyed by user id, with `Version` and `IsActive`.
  Removing marks it inactive. Adding again reuses the row and raises the version.
- **Rationale**: The key enforces one restaurant per person, and one version sequence per person
  means an old message cannot restore access.
- **Trade-off**: Moving someone overwrites their old restaurant; there is no audit history.
- **Rejected**: A row per restaurant and person, which needs an extra rule and ordering across rows.

## R4 Repeated and racing answers

- **Decision**: The order records `AcceptedAt` and `ReadyAt`. A repeat of an answer already
  recorded returns 200 with the current state. Otherwise the order must be in the right state, and
  for accept or reject `DeadlineAt` must be in the future, else 409. `RowVersion` decides races:
  the loser reloads and applies the same rules once more.
- **Rationale**: No idempotency key is needed because the order itself shows what was answered.
- **Note**: A repeat accept after a failed capture returns 200 with the order cancelled.

## R5 Capture

- **Decision**: `CapturePayment` only records the request; Payment's existing worker calls the
  provider with the order id as key. After an unclear call it asks `FindAsync` first, and calls
  capture again only if the money is still just held. Retry uses the existing one-minute delay.
- **Failure**: A refused capture publishes `CaptureFailed`; the hold stays until Ordering's
  `VoidPayment`, the same release path as every other cancellation.
- **Guard**: A release is never applied to captured money (refunds are spec 007).

## R6 The 5-minute capture limit

- **Decision**: `Capturing` sets `DeadlineAt`. When it passes, the worker logs an error, counts
  `methi_capture_overdue_total`, clears the deadline and leaves the state alone.
- **Note**: `Order.Expire` today cancels any state with a deadline; it must switch on the state.

## R7 Basket after cancellation

- **Decision**: Restore only for payment declined, payment timed out and capture failed. Not for a
  rejection or an unanswered order.

## R8 Announcements with no reader yet

- **Decision**: Bind `OrderConfirmed` and `OrderReady` to the existing Notification and Delivery
  queues, whose messages expire after 24 hours. `StaffChanged` is bound to Ordering only.
- **Rationale**: Publishing is mandatory, so an unbound message would stay in the outbox.

## R9 Existing orders

- **Decision**: The queue shows orders with `ReachedRestaurantAt`. The migration sets it from
  `PlacedAt` for orders awaiting the restaurant or cancelled because it did not answer.

## R10 Contract versions

- **Decision**: Stay on `v1` and add values to the order status and cancellation reason lists.
  Ordering 0.5.0, gateway 0.7.0, Catalog 0.5.0, messages 0.3.0.
- **Rationale**: On 0.x a minor bump is how the breaking-change check accepts this, and the only
  client is updated in the same change.

## R11 Mock provider

- **Decision**: New tokens that authorise normally and differ at capture: `tok_capture_fail`
  (refused), `tok_capture_late` (captures, answers too slowly), `tok_capture_silent` (never
  answers, takes nothing). The checkout page's list gains them.

## R12 Sample data

- **Decision**: Give the sample staff user a fixed id in the Keycloak realm and seed its link to one
  restaurant. An existing Keycloak volume keeps its old id until it is recreated.
