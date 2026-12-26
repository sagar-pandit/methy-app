# Restaurant response, capture and kitchen

Starts with the order in `AwaitingRestaurant`. Decision:
[ADR-004](../adr-004-order-saga-and-payment.md).

Built by [spec 006](../../../specs/006-restaurant-orders/spec.md), except the reminder, "cannot
complete" with its refund, and the driver search.

```mermaid
flowchart TD
  A["Restaurant sees the new order"] --> B{"Response before deadline?<br/>(one reminder is sent)"}
  B -- No --> X["Cancel order and void<br/>(see Cancel and refund)"]
  B -- Yes --> C{"Caller is staff of<br/>this restaurant?"}
  C -- No --> D["403"]
  C -- Yes --> E{"Order still AwaitingRestaurant?<br/>(rowversion check)"}
  E -- No --> F["409: reload the order"]
  E -- "Yes, reject" --> X
  E -- "Yes, accept" --> G["Order = Capturing,<br/>send CapturePayment"]
  G --> H{"Capture result?"}
  H -- "Unknown" --> I["Stay Capturing: Payment retries<br/>with the same key or checks the provider.<br/>Admin is alerted at the deadline"]
  I --> H
  H -- "CaptureFailed" --> X
  H -- "PaymentCaptured" --> J["Order = Preparing,<br/>publish OrderConfirmed"]
  J --> K["Delivery starts the driver search"]
  J --> L["Kitchen prepares the food"]
  L --> Q{"Staff action: is the order<br/>still Preparing?"}
  Q -- "Yes, mark ready" --> M["Order = Ready,<br/>publish OrderReady"]
  Q -- "Yes, cannot complete" --> Y["Cancel order and refund<br/>(see Cancel and refund)"]
  Q -- "No: already picked up or cancelled" --> T["409: reload the order"]
```

Staff actions here are checked against the restaurant and `rowversion`, like accept and reject.
