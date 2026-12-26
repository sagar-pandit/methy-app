# Quickstart: check restaurant and menu management

## Prerequisites

The local stack as in the root `README.md`. Sample users: `admin@methi.local`,
`staff@methi.local` (linked to the Spice Garden in Pune), `customer@methi.local`. Paths and bodies:
[contracts/changes.md](./contracts/changes.md).

## Scenarios

| # | Do | Expect |
|---|---|---|
| 1 | Admin adds a restaurant in Pune | 201, `isActive` false; not in the customer's list |
| 2 | Admin activates it | 409 naming the missing hours and dish |
| 3 | Admin sets hours, adds a section and a dish, activates | customers in Pune see it |
| 4 | Customer orders the dish within 10 seconds | the order is placed |
| 5 | Admin sends the same restaurant again | 409 |
| 6 | Staff open their restaurant, add a dish, change its price | the customer's menu shows it |
| 7 | Customer adds that dish to the basket; staff remove it; customer checks out | refused |
| 8 | Staff change a dish of another restaurant | 404 |
| 9 | Staff send an empty week, customer checks out | refused as closed |
| 10 | Admin deactivates a restaurant with an order in progress | hidden; staff can still finish the order |
| 11 | Admin deactivates a city with an active restaurant | 409 |
| 12 | Stop Ordering, change a price, start Ordering | the new price applies |

## Tests

```bash
dotnet test backend/Methi.slnx
```
