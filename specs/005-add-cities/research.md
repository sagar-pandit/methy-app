# Research: Cities

## R1. Where names live

**Decision**: `Cities` holds the city; `CityNames` holds its name and alternative names, with one
unique index over all of them.

**Rationale**: the database then stops two cities sharing any name, even when two admins add at once.
The default collation ignores case; the code trims.

**Alternatives**: a text list on `City` (uniqueness only in code, and racy).

## R2. Upgrading existing data

**Decision**: one migration creates the two tables, fills them from the distinct trimmed
`Restaurants.City` values, adds the known alternative names, sets `CityId`, then drops `City`.

**Rationale**: no manual step (FR-011). On a new database the tables start empty and the sample data
fills them, inserting only what is missing by name.

**Alternatives**: keeping both columns (two sources of truth).

## R3. How Ordering learns alternative names

**Decision**: add an optional `cityAliases` array to `RestaurantChanged`. `city` keeps its meaning.

**Rationale**: compatible both ways. Old messages have no field, and `MessageJson` ignores unknown
ones. The restaurant version is unchanged, and Ordering already reapplies an equal version, so the
existing `catalog-republish` step in Docker Compose fills the copies on upgrade.

**Alternatives**: a `CityChanged` message (names cannot change after adding, so nothing needs it).

**Limit**: until the republish arrives, only the city's name is accepted.

## R4. Versioning

**Decision**: only the restaurant list gets `/api/v2`. Cities and admin endpoints are new, so they
start at `v1`. Both lists share one query.

**Rationale**: a required parameter is breaking; added paths are not, so the oasdiff check passes.

## R5. Comparing the delivery city

**Decision**: trim, then ordinal ignore-case against the copy's city and aliases, in
`CheckoutRules.Refusal`. Code `delivery-city-mismatch`, status 409 like other refusals. The order
stores what the customer typed. The refusal carries the restaurant's `city`, so the page can name
it.

## R6. Finding an inactive city again

**Decision**: add `GET /api/v1/admin/cities`, which includes inactive cities.

**Rationale**: the public list hides them, so an admin could not get the id to reactivate one (FR-009).
This endpoint is an addition to the approved outline.

## R7. Tests that assume any city

`e2e/Tests/OrderingTests.cs` types "Chennai" but orders from whichever restaurant is open. It must
type that restaurant's city.
