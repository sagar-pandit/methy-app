# Tasks: Cities

**Input**: [spec.md](./spec.md), [plan.md](./plan.md), [research.md](./research.md),
[data-model.md](./data-model.md), [contracts/](./contracts/), [quickstart.md](./quickstart.md)

Tests are included because the constitution requires them. Write each story's tests first and see
them fail. Paths are from the repository root; `Catalog/`, `Ordering/` and `tests/` mean
`backend/src/Methi.Services.Catalog/`, `backend/src/Methi.Services.Ordering/` and `backend/tests/`.

## Phase 1: Setup

- [X] T001 Install the .NET SDK required by `global.json`, start the Docker daemon, and record that `dotnet test backend/Methi.slnx` and `npm test -- --watch=false` in `frontend/methi-app` pass before any change
- [X] T002 [P] Add the four operations from `contracts/catalog-service.openapi.yml` to `api/catalog-service.openapi.yml` (version 0.4.0) and `api/gateway.openapi.yml` (version 0.6.0)
- [X] T003 Add the `delivery-city-mismatch` code and its `city` field from `contracts/changes.md` to `POST /api/v1/orders` in `api/ordering-service.openapi.yml` (version 0.4.0) and `api/gateway.openapi.yml` (after T002)
- [X] T004 [P] Add optional `cityAliases` to `RestaurantChanged` in `api/messaging.asyncapi.yml` (version 0.2.0)

## Phase 2: Foundational (blocks all stories)

- [X] T005 Add `City` and `CityName` in `Catalog/Cities/City.cs` and `Catalog/Cities/CityName.cs` (`data-model.md` `City.Id`, `City.IsActive`, `CityName.Name`, `CityName.CityId`, `CityName.IsPrimary`)
- [X] T006 Configure them in `Catalog/Data/CityConfiguration.cs`, with a unique index on `CityName.Name` and one primary name per city (`data-model.md` `CityName.Name`, `CityName.IsPrimary`); add the `DbSet`s in `Catalog/Data/CatalogDbContext.cs`
- [X] T007 Replace the `City` text with `CityId` and a navigation in `Catalog/Restaurants/Restaurant.cs` and `Catalog/Data/RestaurantConfiguration.cs` (`data-model.md` `Restaurant.CityId`)
- [X] T008 Read the city's primary name in `Catalog/Restaurants/GetRestaurant.cs`, `Catalog/Publishing/MenuSnapshots.cs` and `Catalog/Administration/ChangeOpeningHours.cs`, loading the city and its names wherever `ToChanged()` is called
- [X] T009 Add the EF migration in `Catalog/Data/Migrations/` that converts existing rows as in research R2 and adds the alternative names from `data-model.md`; its `Down` restores the text column
- [X] T010 Fill `Cities` and `CityNames` in `infra/docker/sql/catalog-sample-data.sql`, inserting only missing rows by name, and set `Restaurants.CityId`
- [X] T011 Add `tests/Methi.Services.Catalog.IntegrationTests/CityMigrationTests.cs`: migrate to `AddVersionsAndOutbox`, insert restaurants (including "pune" and " Pune "), migrate up, check one city per name, its alternative names and every restaurant's city; also check that loading the sample data twice adds nothing

**Checkpoint**: all existing tests pass.

## Phase 3: User Story 1 - Browse the restaurants of a city (P1, MVP)

**Goal**: list cities, then one city's restaurants.

**Independent test**: the city lists together hold every active restaurant exactly once.

- [X] T012 [P] [US1] Add `tests/Methi.Services.Catalog.IntegrationTests/CityBrowsingTests.cs` for the story's scenarios, paging beyond the end, and missing, malformed, unknown and inactive `cityId`
- [X] T013 [P] [US1] Add route tests for anonymous `/api/v1/cities` and `/api/v2/restaurants`, and that the request limit applies to the new list, in `tests/Methi.Gateway.Tests/CatalogRouteTests.cs`
- [X] T014 [US1] Add `GET /api/v1/cities` in `Catalog/Cities/ListCities.cs` and map it in `Catalog/Program.cs`
- [X] T015 [US1] Add `GET /api/v2/restaurants` in `Catalog/Restaurants/ListRestaurants.cs`, sharing the v1 paging query; 400 and 404 as in the contract
- [X] T016 [US1] Add the two public Catalog routes in `backend/src/Methi.Gateway/appsettings.json`

**Checkpoint**: story 1 works on its own.

## Phase 4: User Story 2 - Deliver only within the restaurant's city (P2)

**Goal**: refuse a delivery city that is not the restaurant's.

**Independent test**: one basket, checked out to its own city, an alternative name and another city.

- [X] T017 [P] [US2] Add unit tests for the rule (case, spaces, alternative name, other city) in `tests/Methi.Services.Ordering.Tests/CheckoutRulesTests.cs`
- [X] T018 [P] [US2] Add refusal tests in `tests/Methi.Services.Ordering.IntegrationTests/CheckoutRefusalTests.cs` (no order, no payment command, basket kept, repeat of an accepted checkout unchanged) and copy tests in `MenuCopyTests.cs` (aliases copied; a message without the field is accepted)
- [X] T019 [P] [US2] Add the `delivery-city-mismatch` case to `frontend/methi-app/src/app/features/checkout/checkout.page.spec.ts`, checking the entered values stay
- [X] T020 [US2] Add optional `CityAliases` to `RestaurantChanged` in `backend/src/Methi.Messaging/Contracts/MenuMessages.cs`, validating up to 5 entries of 1 to 100 characters
- [X] T021 [US2] Send the alternative names from `Catalog/Publishing/MenuSnapshots.cs` and cover them in `tests/Methi.Services.Catalog.IntegrationTests/RepublishTests.cs`
- [X] T022 [US2] Add `CityAliases` to `Ordering/MenuCopy/CopiedRestaurant.cs` and `RestaurantChangedHandler.cs`, with an EF migration in `Ordering/Data/Migrations/` (`data-model.md` `CopiedRestaurant.CityAliases`)
- [X] T023 [US2] Refuse with `delivery-city-mismatch` in `Ordering/Orders/CheckoutRules.cs` (research R5) returning the restaurant's `city` in the problem through `Ordering/Orders/CheckoutResult.cs` and `PlaceOrder.cs`
- [X] T024 [P] [US2] Add the message from `contracts/changes.md` to `frontend/methi-app/src/app/features/checkout/refusal.ts`
- [X] T025 [US2] In `e2e/Tests/OrderingTests.cs`, type the chosen restaurant's city and PIN code at checkout instead of "Chennai"

**Checkpoint**: stories 1 and 2 work.

## Phase 5: User Story 3 - Manage cities (P3)

**Goal**: admins list, add, deactivate and reactivate cities.

**Independent test**: add a city, see it listed, deactivate it, see it gone.

- [X] T026 [P] [US3] Add `tests/Methi.Services.Catalog.IntegrationTests/CityAdminTests.cs`: the story's scenarios, blank and overlong names, more than 5 alternatives, two simultaneous adds, repeated activation, 401 and 403
- [X] T027 [US3] Add `GET` and `POST /api/v1/admin/cities` and `PATCH /api/v1/admin/cities/{cityId}` in `Catalog/Administration/ManageCities.cs` and map them in `Administration/Admin.cs` (`data-model.md` `CityName.Name`, `CityName.IsPrimary`, `City.IsActive`); a unique-index violation answers 409

**Checkpoint**: all stories work.

## Phase 6: Polish

- [X] T028 [P] Update the Catalog and Ordering rows and city data in `docs/architecture/target-architecture.md` and `docs/architecture/flows/02-browse-restaurants.md`, and add the new requests to `postman/`
- [ ] T029 Run `quickstart.md`, including the upgrade from `main` and the timing of the city requests (SC-002), then the full backend, frontend and E2E tests, Spectral on `api/`, and check coverage stays at 70% or more

**T029 is open.** Done: the upgrade from `main`, the timing (95th percentile 3 ms for cities, 7 ms
for a city's restaurants, called on Catalog directly), Spectral, oasdiff, coverage (96.5% of lines)
and the frontend tests. Not run, because Keycloak comes from `quay.io`, which the cloud environment
blocks: the 26 gateway integration tests, the E2E tests and the full Compose stack.

## Dependencies

- Phase 1, then Phase 2, then the stories.
- US1 and US3 need only Phase 2. US2 needs only Phase 2 too; T021 and T008 share `MenuSnapshots.cs`.
- US3's "gone from the list" check uses US1's `GET /api/v1/cities`.
- T002 comes before T003 (same file).

## Parallel opportunities

- T002 and T004
- US1: T012 and T013
- US2: T017, T018, T019; T024 alongside T020 to T023

## Strategy

MVP is Phases 1 to 3. Then add US2, then US3, checking each at its checkpoint. Commit and push after
each phase.
