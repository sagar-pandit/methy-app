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

## Cities

Every restaurant belongs to a city. `GET /api/v1/cities` lists the active cities, and
`GET /api/v2/restaurants?cityId=` lists one city's restaurants; an unknown or inactive city is a
`404`. `v1` still lists every restaurant, and the app uses it until it has a city picker.
Administrators add cities and turn them off and on; a city with active restaurants stays on. A city
may have alternative names, such as "Bombay", which a delivery address may use.
