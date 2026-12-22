# Live order updates and driver location

Decision: [ADR-006](../adr-006-live-updates-and-location.md).

## Subscribe

```mermaid
flowchart TD
  A["App opens a WebSocket through the gateway"] --> B{"Valid session<br/>and allowed origin?"}
  B -- No --> C["Refuse connection"]
  B -- Yes --> D["Ask to follow an order or a restaurant"]
  D --> E{"Caller's own order,<br/>or own restaurant?"}
  E -- No --> F["Refuse subscription"]
  E -- Yes --> G["Join the group"]
  G --> H["Load current state through the API"]
  H --> I["Receive updates"]
  I --> J{"Connection lost?"}
  J -- Yes --> A
  J -- No --> I
```

The state is loaded after joining the group, so no update falls between the two.

## Order updates

```mermaid
flowchart TD
  A["Order event on RabbitMQ"] --> B["One Notification replica consumes it"]
  B --> C["Send to the group through the Redis backplane"]
  C --> D["The replica holding the connection<br/>pushes it to the app"]
```

## Driver location

```mermaid
flowchart TD
  A["Driver client sends location every 5 s"] --> B{"Valid token, and driver<br/>has an active job?"}
  B -- No --> C["Reject"]
  B -- Yes --> D["Delivery stores the latest point in Redis"]
  D --> F["Now and then, also save<br/>a point to SQL Server"]
  D --> G["Push to the order's group<br/>through the Redis backplane"]
```
