# Contract changes

## Messages (`api/messaging.asyncapi.yml`, 0.3.0)

| Message | Routing key | Exchange | Fields | Read by |
|---|---|---|---|---|
| `StaffChanged` | `staff.changed` | events | `userId`, `restaurantId`, `version`, `isActive` | Ordering |
| `CapturePayment` | `payment.capture` | commands | `orderId` | Payment |
| `PaymentCaptured` | `payment.captured` | events | `orderId` | Ordering |
| `CaptureFailed` | `payment.capture-failed` | events | `orderId` | Ordering |
| `OrderConfirmed` | `order.confirmed` | events | `orderId`, `restaurantId` | none yet (Notification, Delivery queues) |
| `OrderReady` | `order.ready` | events | `orderId`, `restaurantId` | none yet (Notification, Delivery queues) |

Ids must not be empty, `userId` is at most 100 characters, `version` is at least 1. The staff name
is not sent.

## Existing APIs

- `ordering-service` 0.5.0 and `gateway` 0.7.0: order status adds `Capturing`, `Preparing`,
  `Ready`; cancellation reason adds `RestaurantRejected`, `PaymentCaptureFailed`.
- `gateway` also gains the staff order and admin staff paths.
- `POST /api/v1/admin/catalog/republish` also sends staff links; its response adds `staff`.
