# Reliable messaging: outbox and inbox

Every message in every other flow goes through these two paths. Decision:
[ADR-003](../adr-003-messaging-outbox-inbox.md).

## Sending

```mermaid
flowchart TD
  A["Service handles a request or message"] --> B["One transaction: change data<br/>and insert outbox row"]
  B --> C["Outbox worker locks unsent rows"]
  C --> D["Publish: persistent, mandatory flag"]
  D --> E{"Broker confirms and<br/>a queue received it?"}
  E -- "No or broker down" --> F["Leave unsent, wait,<br/>alert if unroutable"] --> C
  E -- Yes --> G["Mark row as sent"]
```

Queues are durable and declared before anything is published, and every message type has at least
one queue. A confirm alone does not prove that any queue received the message.

A crash between publish and "mark as sent" sends the message again. The inbox handles that.

## Receiving

```mermaid
flowchart TD
  A["Consumer receives a message"] --> B{"Message ID already in inbox?"}
  B -- Yes --> C["Acknowledge and skip"]
  B -- No --> D{"Can the current state<br/>accept it?"}
  D -- Yes --> E["One transaction: change data,<br/>record ID in inbox, write outbox"]
  E --> F{"Committed?"}
  F -- Yes --> G["Acknowledge"]
  F -- No --> H{"Retries left?"}
  H -- Yes --> I["Retry after a delay"] --> A
  H -- No --> J["Dead-letter queue, raise alert"]
  D -- "No: it is out of date" --> K["Record ID, run any compensation<br/>(for example void), acknowledge"]
  D -- "No: it arrived early" --> L["Do not drop it: retry after a delay"]
  L --> H
```

"Early" means, for example, `Delivered`
arriving before `PickedUp`.
