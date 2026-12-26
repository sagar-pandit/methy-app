# Data Model: Cities

## Catalog (`methi_catalog`)

**City**

| Field | Rules |
|---|---|
| Id | GUID |
| IsActive | default true |

**CityName**

| Field | Rules |
|---|---|
| Name | 1 to 100 characters, trimmed, unique across all cities ignoring case |
| CityId | required, foreign key |
| IsPrimary | exactly one primary name per city; up to 5 others |

**Restaurant** (changed): `City` text is replaced by `CityId`, required, foreign key, no cascade
delete. Index on `(CityId, IsActive, Name)`.

**States**: active ⇄ inactive. Deactivation is refused while the city has active restaurants.
Repeating the current state changes nothing. Cities are never deleted.

## Ordering (`methi_ordering`)

**CopiedRestaurant** (changed): adds `CityAliases`, a list of text, empty by default. `City` stays.

Orders and saved delivery details are unchanged.

## Sample data

| City | Alternative name |
|---|---|
| Bengaluru | Bangalore |
| Mumbai | Bombay |
| Kolkata | Calcutta |
| Chennai | Madras |
| Kochi | Cochin |
| Pune | Poona |
| Delhi | New Delhi |

Ahmedabad, Hyderabad, Jaipur and Lucknow have none.
