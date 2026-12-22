# Menu and staff changes

Keeps the menu, restaurant and staff copies held by Ordering and Notification up to date. Decision:
[ADR-005](../adr-005-data-ownership.md). Publishing and consuming follow
[reliable messaging](04-reliable-messaging.md).

```mermaid
flowchart TD
  A["Staff changes a menu item, price, opening hours,<br/>address or staff member"] --> B{"Caller works at<br/>this restaurant, or is admin?"}
  B -- No --> C["403"]
  B -- Yes --> D["Catalog saves the change (removals are marked inactive),<br/>raises the version and writes the outbox,<br/>in one transaction"]
  D --> E["Publish MenuChanged, RestaurantChanged<br/>or StaffChanged"]
  E --> F["Ordering updates menu, restaurant<br/>and staff copies"]
  E --> G["Notification updates staff copy"]
  F --> H{"Version older than copy?"}
  G --> H
  H -- Yes --> I["Ignore"]
  H -- No --> J["Apply to copy<br/>(the same version may repair it)"]

  K["Copy is suspected wrong"] --> L["Admin asks Catalog to republish everything"] --> E

```

- Menu items, restaurant details and staff records are versioned, so an old message cannot restore
  a removed item or staff member's access.
- Nothing is hard-deleted, so a republish also removes inactive records from copies.
