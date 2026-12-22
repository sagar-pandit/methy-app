# Cancel and refund

Every cancellation goes through Ordering. Payment decides between void and refund from its own
record. Decision: [ADR-004](../adr-004-order-saga-and-payment.md).

## Ordering: cancel

```mermaid
flowchart TD
  A["Customer cancels"] --> B{"Order is PendingPayment<br/>or AwaitingRestaurant?"}
  B -- No --> C["409: too late to cancel"]
  B -- Yes --> H

  D["Payment declined or deadline passed,<br/>restaurant rejects, is silent or<br/>cannot complete, capture failed"] --> H
  E["Preparing or Ready: no driver before<br/>the deadline, or an admin cancels"] --> H

  H{"State still allows it<br/>and rowversion unchanged?"}
  H -- No --> I["Reload: re-check, or ignore<br/>if no longer relevant"]
  H -- Yes --> J["One transaction: order = Cancelled,<br/>outbox OrderCancelled and,<br/>if money may be held, VoidPayment or RefundPayment"]
  J --> K["Delivery stops searching or releases the driver"]
  J --> L["Notification tells customer and restaurant"]
  J --> M["Payment returns the money"]
```

## Payment: return the money

```mermaid
flowchart TD
  A["VoidPayment or RefundPayment"] --> B["Record the cancellation for this order"]
  B --> C{"Payment status?"}
  C -- "Not started or declined" --> D["Nothing to return"]
  C -- "Pending: unknown" --> E["Wait for the result,<br/>then void if it succeeded"]
  C -- Authorised --> F["Void"]
  C -- Captured --> G["Refund"]
  C -- "Already voided or refunded" --> H["Nothing to do"]
  E -- Authorised --> F
  E -- Declined --> D
  F --> I{"Provider succeeds?"}
  G --> I
  I -- Yes --> J["Publish PaymentVoided or PaymentRefunded"]
  I -- No --> K{"Retries left?"}
  K -- Yes --> C
  K -- No --> L["Add to admin list"]
```

Ordering records `PaymentVoided` and `PaymentRefunded`.

A failed delivery is different: the order becomes `DeliveryFailed`, and an admin decides whether to
refund.
