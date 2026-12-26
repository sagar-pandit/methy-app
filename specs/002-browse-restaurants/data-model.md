# Data Model: Browse Restaurants and Menus

Database `methi_catalog`, owned by Catalog. Nothing in this feature changes the data after it is loaded. The reasons are in [research.md](./research.md).

```mermaid
erDiagram
  Restaurant ||--o{ OpeningPeriod : "is open during"
  Restaurant ||--o{ MenuSection : has
  MenuSection ||--o{ MenuItem : contains
```

## Restaurant

| Field         | Type            | Rules                                     |
| ------------- | --------------- | ----------------------------------------- |
| `Id`          | GUID            | Primary key, used in links                |
| `Name`        | text, up to 100 | Required, not unique                      |
| `Cuisine`     | text, up to 50  | Required                                  |
| `AddressLine` | text, up to 200 | Required                                  |
| `City`        | text, up to 100 | Required                                  |
| `Pincode`     | text, 6         | Required, six digits, first digit not 0   |
| `IsActive`    | yes/no          | Inactive restaurants are treated as absent |

Index on `IsActive`, `Name`.

## OpeningPeriod

| Field          | Type                | Rules                         |
| -------------- | ------------------- | ----------------------------- |
| `Id`           | number              | Primary key                   |
| `RestaurantId` | GUID                | Belongs to one restaurant     |
| `Day`          | day of the week     | The day the period starts     |
| `OpensAt`      | time of day         | India time, included          |
| `ClosesAt`     | time of day         | India time, not included      |

- `ClosesAt` later than `OpensAt`: closes the same day.
- `ClosesAt` earlier than `OpensAt`: closes the next day.
- Both equal: open for 24 hours.
- A restaurant may have several periods a day. No periods on a day means closed.

Index on `RestaurantId`, `Day`.

## MenuSection

| Field          | Type            | Rules                       |
| -------------- | --------------- | --------------------------- |
| `Id`           | GUID            | Primary key                 |
| `RestaurantId` | GUID            | Belongs to one restaurant   |
| `Name`         | text, up to 100 | Required                    |
| `SortOrder`    | number          | Order within the restaurant |

A section with no active items is not shown.

## MenuItem

| Field          | Type            | Rules                                                          |
| -------------- | --------------- | -------------------------------------------------------------- |
| `Id`           | GUID            | Primary key                                                    |
| `SectionId`    | GUID            | Belongs to one section                                         |
| `Name`         | text, up to 100 | Required                                                       |
| `Description`  | text, up to 500 | May be empty                                                   |
| `Price`        | `decimal(10,2)` | Rupees, greater than 0                                         |
| `IsVegetarian` | yes/no          | Items with egg are not vegetarian                              |
| `IsAvailable`  | yes/no          | No: shown, but marked unavailable                              |
| `IsActive`     | yes/no          | No: removed from the menu and never shown                      |
| `SortOrder`    | number          | Order within the section                                       |

The database checks the price rule and the pincode format.

## Calculated values

- **Open now**: true if any opening period applies at the current India time. It is never stored.
- **List order**: open first, then `Name`, then `Id`. `Id` keeps the order stable when names match.

### Opening examples

| Period                | Checked at     | Result |
| --------------------- | -------------- | ------ |
| Friday 11:00 to 23:00 | Friday 11:00   | Open   |
| Friday 11:00 to 23:00 | Friday 23:00   | Closed |
| Friday 18:00 to 02:00 | Friday 17:59   | Closed |
| Friday 18:00 to 02:00 | Saturday 01:59 | Open   |
| Friday 18:00 to 02:00 | Saturday 02:00 | Closed |
| Friday 18:00 to 02:00 | Friday 01:00   | Closed |
| Friday 00:00 to 00:00 | Friday 12:00   | Open   |
| Saturday 18:00 to 02:00 | Sunday 01:00 | Open   |

The last row checks the step from Saturday to Sunday, where the day number returns to zero.

## Sample data

50 active restaurants, including at least one of each:

- Open 24 hours every day, and one with no opening hours
- A lunch and a dinner period on the same day
- A period that runs past midnight
- An empty menu
- An unavailable item, an inactive item, and a half and full plate of one dish
- Vegetarian and non-vegetarian items, including one with egg, marked non-vegetarian
- Two restaurants with the same name

There is also one inactive restaurant, which must never appear.

## Not included yet

Version numbers and an outbox table arrive with `004-menu-management`, when Catalog starts publishing changes.
