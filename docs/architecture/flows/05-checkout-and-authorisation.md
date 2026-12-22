# Checkout and payment authorisation

Ends when the restaurant can see the order, or the order is cancelled. Decision:
[ADR-004](../adr-004-order-saga-and-payment.md).

## Ordering: accept the checkout

```mermaid
flowchart TD
  A["Customer places order<br/>(idempotency key, basket, shown prices,<br/>payment token)"] --> B{"Signed in and CSRF valid?"}
  B -- No --> C["401 or 403"]
  B -- Yes --> D{"Key already used<br/>by this customer?"}
  D -- "Yes, same basket" --> E["Return the existing order"]
  D -- "Yes, different basket" --> F["Reject"]
  D -- No --> G{"Restaurant open, items available,<br/>prices match Ordering's copy?"}
  G -- No --> H["409: customer confirms the new basket"]
  G -- Yes --> I["One transaction: order = PendingPayment,<br/>deadline, outbox AuthorisePayment<br/>with the payment token"]
  I --> J["202 Accepted"]
```

## Payment: authorise

```mermaid
flowchart TD
  A["Payment receives AuthorisePayment"] --> B{"Cancellation already<br/>recorded for this order?"}
  B -- Yes --> C["Do not authorise"]
  B -- No --> D["Save payment as Pending,<br/>then call the provider with an idempotency key"]
  D --> E{"Result?"}
  E -- Approved --> F["Publish PaymentAuthorised"]
  E -- Declined --> G["Publish PaymentDeclined"]
  E -- "Timeout: unknown" --> H["Stay Pending: retry with the same key<br/>or check with the provider"]
  H --> E
```

## Ordering: handle the result

```mermaid
flowchart TD
  A["PaymentAuthorised"] --> B{"Order still PendingPayment?"}
  B -- Yes --> C["AwaitingRestaurant, set response deadline,<br/>publish OrderAwaitingRestaurant"]
  C --> D["Notification alerts the restaurant"]
  B -- "No, Cancelled" --> E["Send VoidPayment"]

  F["PaymentDeclined"] --> G{"Order still PendingPayment?"}
  G -- Yes --> H["Cancelled, publish OrderCancelled"]
  G -- No --> I["Ignore"]

  J["Payment deadline passed<br/>while PendingPayment"] --> K["Cancelled, send VoidPayment,<br/>publish OrderCancelled"]
```

The payment token is sent only to Payment, in the `AuthorisePayment` command, never in an event.
