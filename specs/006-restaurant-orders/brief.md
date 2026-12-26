# Spec 006 brief: restaurant order API

Input for `/speckit-specify`. Not yet a specification.

## Context

A paid order waits for the restaurant, but nothing can answer it, so every one is cancelled after
8 minutes. Spec 006 lets restaurant staff accept or reject orders, takes the money on accept, and
marks food ready. It is the next part of build step 3 (`docs/architecture/flows/06`, ADR-004).
Backend and contracts first, as with cities.

## Scope

**In**

1. **Staff linking:** an admin adds and removes staff for a restaurant. Catalog owns the records and
   publishes `StaffChanged`; Ordering keeps a copy. Removals are marked inactive and versioned, and
   republish includes them.
2. **Order queue:** staff list and view orders of their own restaurant only.
3. **Accept or reject:** allowed only while the order is `AwaitingRestaurant`. The 8-minute limit
   stays. Reject cancels and voids.
4. **Capture:** accept moves the order to `Capturing` and sends `CapturePayment`.
   `PaymentCaptured` moves it to `Preparing` and publishes `OrderConfirmed`. `CaptureFailed` cancels
   and voids. An unknown result is retried or checked with the provider; after 5 minutes an admin
   is alerted and the order stays `Capturing`.
5. **Kitchen:** staff mark a `Preparing` order ready, which publishes `OrderReady`.
6. **Customer view:** the existing order pages show the new states correctly (the one screen change).

**Out**

- The 90-second reminder, live updates, email and Notification's staff copy.
- Staff screens, and staff editing their menu, prices or hours.
- Customer or admin cancel, "cannot complete", and refunds (spec 007).
- Payment webhooks and reconciliation (spec 008). Delivery and drivers.

## User stories

| Priority | Story |
|---|---|
| P1 | Staff see waiting orders and accept one; the money is taken and preparation starts |
| P1 | Staff reject an order; the customer is not charged |
| P2 | Admin links and unlinks staff |
| P2 | Staff mark an order ready |
| P3 | A failed or unknown capture is handled safely |

## Rules that must hold

- A caller sees or changes only orders of a restaurant they are linked to; others are refused.
- Only Ordering changes order state.
- Accept racing the deadline, or two staff answering at once: exactly one wins, the other is told
  to reload (409).
- Repeated or late messages never capture twice or revive a cancelled order.
- Staff see only the customer data needed to prepare the order.

## Code it builds on

| Area | Where | Note |
|---|---|---|
| Order states | `backend/src/Methi.Services.Ordering/Orders/Order.cs` | add `Capturing`, `Preparing`, `Ready` and new cancel reasons |
| Deadlines | `.../Orders/Deadlines.cs` | `Expire` cancels whatever has a deadline; `Capturing` must alert instead |
| Basket return | `.../Orders/Cancellation.cs` | decide per new reason |
| Payment | `backend/src/Methi.Services.Payment/Payments/`, `Provider/` | add capture; the mock needs failing and late capture tokens |
| Messages | `backend/src/Methi.Messaging/Contracts/` | staff and capture messages, `OrderConfirmed`, `OrderReady` |
| Admin API | `backend/src/Methi.Services.Catalog/Administration/` | follow `ManageCities.cs` |
| Copies | `RestaurantChanged` handler in Ordering | same version rules for staff |
| Identity | `infra/docker/keycloak/methi-realm.json` | `restaurant-staff` role and sample user exist |
| Gateway, contracts | gateway `appsettings.json`, `api/` | new routes; OpenAPI and AsyncAPI written first, versions bumped |

## Defaults to confirm in `/speckit-clarify`

1. An admin adds staff by their Keycloak user id; the role is granted in Keycloak separately.
2. One staff account belongs to one restaurant; a restaurant can have several staff.
3. A rejected order does not return items to the basket; a failed capture does.
4. "Alert an admin" means an error log and a metric, with no admin screen or list.
5. Who consumes `OrderConfirmed` and `OrderReady` until Delivery exists.

## Success measures

- A staff member can take an order from waiting to ready using the API alone.
- No order is prepared without captured money, and no rejected order is charged.
- Failure tests cover duplicate accept, accept at the deadline, and lost or repeated capture results.
- Coverage stays at 70% or more; existing tests still pass.
