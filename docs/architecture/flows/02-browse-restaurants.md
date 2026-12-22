# Browse restaurants and menus

The first slice to build. It is assumed to be public, with no sign-in.

```mermaid
flowchart TD
  A["Customer opens restaurant list or menu"] --> B["Angular calls GET /api/v1/..."]
  B --> C{"Gateway: within rate limit?"}
  C -- No --> D["429, app retries later"]
  C -- Yes --> E["Gateway routes to Catalog"]
  E --> F{"Request valid?"}
  F -- No --> G["400"]
  F -- Yes --> H["Catalog reads a page from its own database"]
  H --> I{"Restaurant found?"}
  I -- No --> J["404"]
  I -- Yes --> K["Return data with open/closed<br/>and item availability"]
  K --> L["Angular shows it"]
```

An empty list is a normal `200` response, not a `404`.
