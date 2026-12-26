# Data Model: Restaurant and Menu Management

All changes are in the Catalog database. No table is added.

## `Restaurants` (changed)

| Field | Rules |
|---|---|
| `Name` | required, 1 to 100, trimmed; now changeable |
| `Cuisine` | required, 1 to 50, trimmed; now changeable |
| `AddressLine` | required, 1 to 200, trimmed; now changeable |
| `Pincode` | six digits, the first not zero; now changeable |
| `CityId` | a known city; now changeable |
| `IsActive` | false when added; now changeable |
| `Version` | raised on every change; decides between changes at the same moment |

Unique: (`CityId`, `Name`, `AddressLine`).

| From | Request | To | Condition |
|---|---|---|---|
| none | add | inactive | city exists |
| inactive | activate | active | an opening period, a current dish, an active city |
| active | deactivate | inactive | none |
| active | move city | active | the new city is active |

## `MenuSections` (changed)

| Field | Rules |
|---|---|
| `Name` | required, 1 to 100, trimmed; now changeable |
| `SortOrder` | 0 to 10,000; now changeable |
| `RowVersion` | new; decides between changes at the same moment |

Unique: (`RestaurantId`, `Name`). Sections are not published, because Ordering does not use them.

## `MenuItems` (changed)

| Field | Rules |
|---|---|
| `Name` | required, 1 to 100, trimmed; now changeable |
| `Description` | at most 500, trimmed, may be empty; now changeable |
| `Price` | 0.01 to 100,000, at most two decimals |
| `IsVegetarian` | required when added; now changeable |
| `IsAvailable` | true when added, unless given |
| `IsActive` | false once removed; never true again |
| `SortOrder` | 0 to 10,000; now changeable |
| `Version` | raised on every change |

Unique: (`SectionId`, `Name`) where `IsActive` is true.

## `Cities` (changed)

`RowVersion` is new. It is raised when the city changes and when a restaurant becomes active in it
(research.md R5).

## Published

| Change | Message |
|---|---|
| Restaurant added, changed, activated, deactivated; hours replaced | `RestaurantChanged` |
| Dish added, changed, removed | `MenuChanged` with that dish |
| Section added or changed | none |
