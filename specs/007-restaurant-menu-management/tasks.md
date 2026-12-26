# Tasks: Restaurant and Menu Management

**Input**: Design documents from `specs/007-restaurant-menu-management/`

Tests are required (constitution III). `[P]` means it can run alongside its neighbours. Below, `Catalog/` is `backend/src/Methi.Services.Catalog/` and `CatalogTests/` is `backend/tests/Methi.Services.Catalog.IntegrationTests/`.

## Phase 1: Contracts

Constitution IV: written before the code.

- [ ] T001 Add the requests and shapes of contracts/changes.md to `api/catalog-service.openapi.yml` (0.6.0)
- [ ] T002 Add the same requests to `api/gateway.openapi.yml` (0.8.0), then run Spectral on `api/`

## Phase 2: Foundational

Blocks every story.

- [ ] T003 Make the fields of data-model.md changeable in `Catalog/Restaurants/Restaurant.cs`, `MenuSection.cs` and `MenuItem.cs`: `Restaurants.Name`, `Restaurants.Cuisine`, `Restaurants.AddressLine`, `Restaurants.Pincode`, `Restaurants.CityId`, `Restaurants.IsActive`, `MenuSections.Name`, `MenuSections.SortOrder`, `MenuItems.Name`, `MenuItems.Description`, `MenuItems.IsVegetarian`, `MenuItems.IsActive`, `MenuItems.SortOrder`; add `MenuSections.RowVersion` and `Cities.RowVersion` in `Catalog/Cities/City.cs`
- [ ] T004 Add the three unique indexes (R3) and row versions in `Catalog/Data/RestaurantConfiguration.cs`, `MenuSectionConfiguration.cs`, `MenuItemConfiguration.cs` and `CityConfiguration.cs`, with a migration under `Catalog/Data/Migrations/`
- [ ] T005 Move the saving that recognises a duplicate, now needed a third time, from `ManageCities.cs` and `ManageStaff.cs` to `Catalog/Data/Saving.cs`, replacing `Catalog/Administration/Conflicts.cs` and telling apart saved, changed meanwhile and duplicate
- [ ] T006 Add `Catalog/Editing/Editor.cs` (R2, R10): the restaurants the caller may edit, none until set, and the log entry and counter for a change; unit tests that it starts with nothing in `backend/tests/Methi.Services.Catalog.Tests/EditorTests.cs`
- [ ] T007 Add the input rules of data-model.md that the framework lacks (not blank, at most two decimals) in `Catalog/Editing/Rules.cs`, with unit tests in `backend/tests/Methi.Services.Catalog.Tests/RulesTests.cs`

## Phase 3: User Story 1, open a new restaurant (P1) 🎯 MVP

**Independent test**: as an admin add a restaurant, hours, a section and a dish, activate it, and see it as a customer.

- [ ] T008 [US1] Tests for adding, activating, what is missing, an inactive or unknown city, wrong input, several identical adds at once, activation against city deactivation at once, and the log entry with the account id but no names (FR-023), in `CatalogTests/RestaurantAdminTests.cs`
- [ ] T009 [US1] Tests for adding sections and dishes as an admin, positions, duplicates and the published messages, in `CatalogTests/MenuTests.cs`
- [ ] T010 [US1] Add `Catalog/Editing/ManagedViews.cs` (the shapes of contracts/changes.md) and `Catalog/Administration/ManageRestaurants.cs` with add, view one, and activate and deactivate (R5, R6), using data-model.md `Restaurants.Name`, `Restaurants.Cuisine`, `Restaurants.AddressLine`, `Restaurants.Pincode`, `Restaurants.CityId`, `Restaurants.IsActive`, `Restaurants.Version`; record each change (FR-023)
- [ ] T011 [US1] Guard city deactivation with data-model.md `Cities.RowVersion` in `Catalog/Administration/ManageCities.cs` (R5)
- [ ] T012 [US1] Add sections in `Catalog/Editing/EditSections.cs` and dishes in `Catalog/Editing/EditItems.cs`, using data-model.md `MenuSections.Name`, `MenuSections.SortOrder`, `MenuItems.Name`, `MenuItems.Description`, `MenuItems.Price`, `MenuItems.IsVegetarian`, `MenuItems.IsAvailable`, `MenuItems.SortOrder`; sort equal positions by name in `Catalog/Restaurants/GetRestaurant.cs` (R8); record each change (FR-023)
- [ ] T013 [US1] Move opening hours to `Catalog/Editing/EditOpeningHours.cs`, allowed for an inactive restaurant (FR-012) and recorded (FR-023); map the admin routes with the editor filter in `Catalog/Administration/Admin.cs`
- [ ] T014 [US1] Order from a restaurant that did not exist before, across services, in `backend/tests/Methi.Saga.IntegrationTests/NewRestaurantTests.cs`; there too, a price changed while Ordering is stopped applies once it is back (SC-006), and a placed order keeps its names and prices and can finish after its restaurant is renamed and deactivated (FR-020)

## Phase 4: User Story 2, staff manage their menu (P1)

**Independent test**: as linked staff add a section and dish, change and remove the dish, and see each on the customer's menu.

- [ ] T015 [US2] Tests for the staff view of the whole restaurant, for changing and removing dishes and sections as admin and staff, a removed dish, another restaurant's records (404), no role, no link and a removed link (403), an inactive restaurant, and changes at the same moment, in `CatalogTests/MenuTests.cs` and `CatalogTests/StaffMenuTests.cs`
- [ ] T016 [US2] Add changing a section (data-model.md `MenuSections.RowVersion`) in `Catalog/Editing/EditSections.cs` and changing and removing a dish (data-model.md `MenuItems.IsActive`, `MenuItems.Version`) in `Catalog/Editing/EditItems.cs`, replacing `Catalog/Administration/ChangeMenuItem.cs` without losing a field of its answer (FR-014); record each change (FR-023)
- [ ] T017 [US2] Add the staff policy, the link check, the view of the caller's restaurant and the routes under `/api/v1/staff/restaurant` in `Catalog/Staffing/StaffRestaurant.cs`; map them in `Catalog/Program.cs`
- [ ] T018 [US2] Add the gateway route in `backend/src/Methi.Gateway/appsettings.json`, with tests in `backend/tests/Methi.Gateway.Tests/CatalogRouteTests.cs` that it reaches Catalog and that `/api/v1/staff/orders` still reaches Ordering

## Phase 5: User Story 3, staff change their opening hours (P2)

**Independent test**: as linked staff replace the week and see it on the customer's page.

- [ ] T019 [US3] Tests for staff hours, wrong hours and an empty week in `CatalogTests/StaffMenuTests.cs`
- [ ] T020 [US3] Map the opening hours for staff in `Catalog/Staffing/StaffRestaurant.cs`

## Phase 6: User Story 4, change or close a restaurant (P2)

**Independent test**: change a restaurant's details, deactivate it, and activate it again.

- [ ] T021 [US4] Tests for each field alone, a null and an empty change, a repeated activation that publishes nothing, moving to an inactive city, an active restaurant moving while that city is deactivated, taking another restaurant's name and address, and changes at the same moment, in `CatalogTests/RestaurantAdminTests.cs`
- [ ] T022 [US4] Add changing the details to `Catalog/Administration/ManageRestaurants.cs` (R5, R6); record each change (FR-023)

## Phase 7: User Story 5, find a restaurant (P3)

**Independent test**: list restaurants, find an inactive one and open it.

- [ ] T023 [US5] Tests for pages, order, both filters and wrong parameters in `CatalogTests/RestaurantAdminTests.cs`
- [ ] T024 [US5] Add the list to `Catalog/Administration/ManageRestaurants.cs`

## Phase 8: Polish

- [ ] T025 [P] Update `README.md`, `api/README.md`, `docs/architecture/flows/03-menu-and-staff-changes.md` (staff do not change the address or staff links), `docs/architecture/target-architecture.md` (build status) and `postman/methi-gateway.postman_collection.json`
- [ ] T026 Run all backend tests, both `dotnet format` checks, `npm run format:check`, Spectral, coverage of 70% or more, and `quickstart.md` on the local stack with the SC-002 timing

## Dependencies

Contracts, then Foundational, then US1. US2 needs US1's handlers; US3 needs US2's staff routes; US4 and US5 need only US1.

## Parallel work

- T008 and T009 touch different files, as do T017 and T018.
- US4 or US5 can be done alongside US2 and US3; US4 and US5 share `ManageRestaurants.cs`, so one after the other.

## Delivery

The MVP is US1 with its foundations: an administrator can open a restaurant. One pull request for the whole feature.
