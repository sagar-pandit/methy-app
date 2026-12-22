# Delivery

Starts when the order is confirmed. Ordering owns the order state and the search, pickup and
delivery deadlines. Delivery owns the job, the driver and the offer. Limits are in
[Deadlines](../target-architecture.md#deadlines).

`OrderCancelled` can also arrive just after assignment, if the deadline fired first. Delivery then
releases the driver.

```mermaid
flowchart TD
  A["Delivery receives OrderConfirmed"] --> B["Create job, look for an available driver"]
  B --> C{"Order cancelled?<br/>(includes Ordering's<br/>no-driver deadline)"}
  C -- Yes --> Z["Stop, release any driver"]
  C -- No --> D{"Driver found?"}
  D -- No --> E["Wait and search again"] --> C
  D -- Yes --> F["Offer the job"]
  F --> G{"Driver accepts in time?"}
  G -- No --> E
  G -- Yes --> H{"Job still unassigned?<br/>(rowversion check)"}
  H -- No --> I["Tell driver the job is taken"]
  H -- Yes --> J["Assign with a new assignment number,<br/>publish DriverAssigned<br/>(Ordering clears the search deadline)"]
  J --> K["Driver goes to the restaurant"]
  K --> Q{"What happens next?"}
  Q -- "Drops out or goes silent" --> R["Release driver, publish DriverUnassigned<br/>(Ordering restarts the search deadline)"] --> C
  Q -- "No pickup before<br/>the pickup deadline" --> U{"Ordering alerts an admin:<br/>cancel the order?"}
  U -- "Yes, refund" --> Z
  U -- "No, keep waiting" --> K
  Q -- "Picks up" --> L["Driver marks picked up, publish PickedUp:<br/>order = OutForDelivery, from Preparing or Ready<br/>(Ordering sets the delivery deadline)"]
  L --> M{"Outcome before the<br/>delivery deadline?"}
  M -- Delivered --> N["Publish Delivered: order = Delivered"]
  M -- Failed --> O["Publish DeliveryFailed:<br/>order = DeliveryFailed, admin decides refund"]
  M -- "No update" --> S["Ordering alerts an admin"]
  S --> T["Admin closes as Delivered or DeliveryFailed,<br/>publish OrderClosed, driver is released"]
```

Ordering applies an assignment message only if its number is newer than the last one, so a late
message cannot undo a newer assignment.
