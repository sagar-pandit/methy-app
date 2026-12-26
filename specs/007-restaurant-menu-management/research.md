# Research: Restaurant and Menu Management

## R1 Request paths

- **Decision**: `/api/v1/admin/...` as today, and `/api/v1/staff/restaurant/...` for staff, both in
  Catalog. The gateway gains one route for the second; it is more specific than
  `/api/v1/staff/{**rest}`, which goes to Ordering, so it wins.
- **Rationale**: The path has no restaurant id, so staff cannot name another restaurant.
- **Rejected**: One set of paths for both roles, which would mix two access rules in each handler.

## R2 Who may edit what

- **Decision**: A scoped `Editor` holds the caller's rights. A filter on each route group sets it:
  any restaurant for administrators, the linked one for staff. Until then it allows nothing. Menu
  handlers start every query from the editor's restaurants.
- **Rationale**: One place to check, and a forgotten filter fails closed.
- **Answers**: No role or no active link: 403. A record outside the editor's restaurants: 404.
- **Note**: Catalog owns the staff links, so a removal applies to the next request.

## R3 Duplicates

- **Decision**: Unique indexes: restaurant (`CityId`, `Name`, `AddressLine`), section
  (`RestaurantId`, `Name`) and dish (`SectionId`, `Name`) among current dishes. A violation is 409.
- **Rationale**: The database decides between requests that arrive together, so no idempotency key
  is needed. Its collation ignores case. The sample data has no duplicates.

## R4 Changes at the same moment

- **Decision**: Keep the version checks on restaurants and dishes, and add a `rowversion` to
  sections. The loser gets 409. No version is asked from the client, so a later save wins.

## R5 An active restaurant needs an active city

- **Decision**: Cities get a `rowversion`. Saving a restaurant that becomes active, or is active
  and moves, also writes its city's row, unchanged. Deactivating a city writes the same row after
  checking for active restaurants. Whichever saves second finds a new row version and gets 409.
- **Rationale**: The rule spans two records, so checking first is not enough. This reuses the
  optimistic checks used everywhere else.
- **Trade-off**: Two restaurants activated in one city at the same moment can also collide; the
  second is told to try again.
- **Rejected**: A serialisable transaction or lock, which needs a retry strategy around it.

## R6 Partial changes

- **Decision**: `PATCH` with optional fields; a missing or null field stays as it is, and a request
  without any field is 400. A restaurant change that alters nothing is answered without raising the
  version or publishing.

## R7 Removing

- **Decision**: `DELETE` marks the dish inactive and raises its version. Repeating it is 204, as
  with staff links. Sections cannot be removed; customers never see one without dishes.

## R8 Positions

- **Decision**: The existing `SortOrder`, called `position` in requests, 0 to 10,000. Without one, a
  new entry gets the highest position plus one. Equal positions are sorted by name, also for customers.

## R9 Contract versions

- **Decision**: Catalog 0.6.0 and gateway 0.8.0. The answer to a dish change gains fields and loses
  none. The messages do not change.

## R10 Logs and counts

- **Decision**: One log entry per saved change with the kind of change, the record's id and the
  account id, and the counter `methi_catalog_changes_total` by kind and role. Names, prices and
  addresses are not logged.
