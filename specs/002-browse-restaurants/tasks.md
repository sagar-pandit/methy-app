# Tasks: Browse Restaurants and Menus

**Input**: Design documents from `/specs/002-browse-restaurants/`

**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md), [contracts/](./contracts/README.md), [quickstart.md](./quickstart.md)

**Tests**: Included, because the constitution (Principle III) requires tests with all new code. Write each test first and see it fail before writing the code.

**Organization**: Tasks are grouped by user story, so each story can be built and tested on its own.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel with its neighbours (different files, no unfinished dependency)
- **[Story]**: The user story the task belongs to
- **R1 to R13** point to the numbered decisions in `research.md`

Short names used below:

- `Catalog/` is `backend/src/Methy.Services.Catalog/`
- `Gateway/` is `backend/src/Methy.Gateway/`
- `Shared/` is `backend/src/Methy.Shared/`
- `app/` is `frontend/methy-app/src/app/`

---

## Phase 1: Setup

**Purpose**: Contracts, packages and projects

- [X] T001 Copy `catalog-service.openapi.yml` and `gateway.openapi.yml` from `specs/002-browse-restaurants/contracts/` over the files in `api/`, then run the Spectral command from `CONTRIBUTING.md`
- [X] T002 Add package versions to `backend/Directory.Packages.props`: `Microsoft.EntityFrameworkCore.SqlServer`, `Microsoft.EntityFrameworkCore.Design` and `Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore` 10.0.16, `Yarp.ReverseProxy` 2.3.0, `Testcontainers.MsSql` 4.17.0, and `Microsoft.Extensions.TimeProvider.Testing` in its latest 10.x version
- [X] T003 [P] Add `dotnet-ef` 10.0.16 to `backend/dotnet-tools.json`
- [X] T004 [P] Exclude `**/Migrations/**` in `backend/coverage.runsettings`, and in `sonar.coverage.exclusions` in `.github/workflows/sonar.yml`
- [X] T005 Create `backend/tests/Methy.Services.Catalog.IntegrationTests/Methy.Services.Catalog.IntegrationTests.csproj`, modelled on the Catalog unit test project plus `Testcontainers.MsSql` and `Microsoft.Extensions.TimeProvider.Testing`, and add it to `backend/Methy.slnx`

**Checkpoint**: `dotnet build backend/Methy.slnx` passes

---

## Phase 2: Foundation

**Purpose**: Everything all three stories need

**⚠️ No story work can start until this phase is complete**

### Shared service setup

- [X] T006 Add tests to `backend/tests/Methy.Shared.Tests/ServiceDefaultsExtensionsTests.cs`: errors without a body and unhandled exceptions return Problem Details with a `traceId` and no exception text, a malformed parameter returns 400 in Development too, a security header already on the response is replaced and not repeated, and `/health` ignores checks tagged `ready`
- [X] T007 Make T006 pass in `Shared/ServiceDefaultsExtensions.cs`: Problem Details, exception handler, status code pages, `ThrowOnBadRequest` off, security headers set in `Response.OnStarting`, and the `ready` filter on `/health` (R4, R5)

### Catalog data

- [X] T008 [P] Create `Catalog/Restaurants/Restaurant.cs` with the fields of the Restaurant table in `data-model.md`, its opening periods and its menu sections
- [X] T009 [P] Create `Catalog/Restaurants/OpeningPeriod.cs` with the fields of the OpeningPeriod table in `data-model.md`
- [X] T010 [P] Create `Catalog/Restaurants/MenuSection.cs` and `Catalog/Restaurants/MenuItem.cs` with the fields of the MenuSection and MenuItem tables in `data-model.md`
- [X] T011 Create `Catalog/Data/CatalogDbContext.cs` and one `IEntityTypeConfiguration` file per entity in `Catalog/Data/`, with the relationships and indexes from `data-model.md`. Apply the field rules defined in `data-model.md` for:
  - `data-model.md` `Restaurant.Id`, `Restaurant.Name`, `Restaurant.Cuisine`, `Restaurant.AddressLine`, `Restaurant.City`, `Restaurant.Pincode` (with a check constraint) and `Restaurant.IsActive`
  - `data-model.md` `OpeningPeriod.Id`, `OpeningPeriod.RestaurantId`, `OpeningPeriod.Day`, `OpeningPeriod.OpensAt` and `OpeningPeriod.ClosesAt`
  - `data-model.md` `MenuSection.Id`, `MenuSection.RestaurantId`, `MenuSection.Name` and `MenuSection.SortOrder`
  - `data-model.md` `MenuItem.Id`, `MenuItem.SectionId`, `MenuItem.Name`, `MenuItem.Description`, `MenuItem.Price` (with a check constraint), `MenuItem.IsVegetarian`, `MenuItem.IsAvailable`, `MenuItem.IsActive` and `MenuItem.SortOrder`
- [X] T012 First write `ReadinessTests.cs` in `backend/tests/Methy.Services.Catalog.Tests/`: with an unreachable database, `/health/ready` answers 503 within 5 seconds and `/health` still answers 200. Then register the `CatalogDbContext` with retry on failure, `TimeProvider.System`, a database check tagged `ready`, and `/health/ready` in `Catalog/Program.cs`. Remove the `sa` connection string from `Catalog/appsettings.Development.json`; running outside Docker uses `dotnet user-secrets`
- [X] T013 Create the first migration in `Catalog/Data/Migrations/` with `dotnet ef migrations add InitialCatalog`, and check that its columns match `data-model.md`

### Local environment

- [X] T014 [P] Add the `methy_catalog` database and a `methy_catalog` login with only the `db_datareader` role to `infra/docker/sql/init.sql`, safe to run again, with the password passed in by `sql-init` in `infra/docker/docker-compose.yml`. Add `CATALOG_DB_PASSWORD` to `.env.example`
- [X] T015 [P] Write `infra/docker/sql/catalog-sample-data.sql` with fixed ids and every case listed under "Sample data" in `data-model.md`. Insert only missing rows, in one transaction, without `GO` so that tests can run it too (R9)
- [X] T016 Add a `migrate` stage to `Catalog/Dockerfile` that builds the EF Core migration bundle. Keep `runtime` as the last stage, because CI builds the last one (R8)
- [X] T017 Add the one-shot `catalog-migrate` and `catalog-seed` services to `infra/docker/docker-compose.yml`, make `methy-catalog` wait for `catalog-seed`, and give Catalog its own login in `infra/docker/docker-compose.override.yml`
- [X] T018 Replace the placeholder in `scripts/seed-db.ps1` with a call that runs `catalog-seed`, and check that `scripts/reset.ps1` still works

### Gateway route

- [X] T019 Write `backend/tests/Methy.Gateway.Tests/CatalogRouteTests.cs` with a small fake Catalog on a free port: the path and query arrive unchanged, `traceparent` is forwarded, each security header has exactly one value, a stopped Catalog gives 502, and a Catalog slower than the timeout gives 504, both as Problem Details. Use a short timeout in the test
- [X] T020 Make T019 pass: add YARP in `Gateway/Program.cs` and the Catalog route with a 10-second timeout in `Gateway/appsettings.json`. Set the Catalog address in `Gateway/appsettings.Development.json` and `infra/docker/docker-compose.yml` (R5)

### Test and app base

- [X] T021 [P] Create `CatalogFixture.cs` in `backend/tests/Methy.Services.Catalog.IntegrationTests/`: start one SQL Server container, run the migrations and the sample data script, and host Catalog with a fake clock. Prove it works with `ReadinessTests.cs` in the same project: `/health/ready` answers 200
- [X] T022 [P] Create `frontend/methy-app/proxy.conf.json` to send `/api` to `http://localhost:5000`, use it in the `serve` section of `frontend/methy-app/angular.json`, and delete the unused `frontend/methy-app/src/environments/` files (R10)
- [X] T023 [P] Set the locale to `en-IN` and turn on route values as component inputs in `app/app.config.ts` (R12)

**Checkpoint**: `docker compose --project-directory infra/docker up --build` starts everything, and `http://localhost:5002/health/ready` answers 200

---

## Phase 3: User Story 1 - Browse the restaurant list (Priority: P1) 🎯 MVP

**Goal**: A visitor sees which restaurants exist and which are open, page by page

**Independent Test**: Load the sample data, open `/restaurants`, and check the restaurants, their status and the paging

### Tests for User Story 1

- [X] T024 [P] [US1] Write `OpeningHoursTests.cs` in `backend/tests/Methy.Services.Catalog.Tests/` covering every row under "Opening examples" in `data-model.md`, two periods in one day, no periods, and the change from UTC to India time
- [X] T025 [P] [US1] Write `RestaurantValidationTests.cs` in `backend/tests/Methy.Services.Catalog.Tests/`: page 0, 10001 and `abc`, and page size 0 and 51, each give 400 with the parameter named. Must run without a database
- [X] T026 [P] [US1] Write `ListRestaurantsTests.cs` in `backend/tests/Methy.Services.Catalog.IntegrationTests/`: open first then by name, all pages together give each of the 50 active restaurants once, the inactive one never appears, a page past the end is 200 and empty, and running the sample data script again adds nothing
- [X] T027 [P] [US1] Write `restaurants.page.spec.ts` in `app/features/restaurants/`: name, cuisine and status in text, a link per restaurant, the empty list message, next and previous limits, and a page past the end offering the first page

### Implementation for User Story 1

- [X] T028 [US1] Create `Catalog/Restaurants/OpeningHours.cs`: the India time conversion and the single opening rule as an expression (R1, R2)
- [X] T029 [US1] Create `Catalog/Restaurants/ListRestaurants.cs` with the endpoint and response types from `api/catalog-service.openapi.yml`, using the rule from T028 for both status and order. Turn on validation and map it in `Catalog/Program.cs` (R3, R4)
- [X] T030 [P] [US1] Create `app/features/restaurants/restaurant.models.ts` with the types from `api/gateway.openapi.yml`
- [X] T031 [US1] Build the list in `app/features/restaurants/restaurants.page.ts`, `.html` and `.scss` with `httpResource`, the page number from the address, and an `h2` heading. Add an HTTP test provider to `app/app.routes.spec.ts` (R11)
- [X] T032 [US1] Create `e2e/Tests/BrowseRestaurantsTests.cs`: open the list without signing in, go through all three pages and back. Delete `e2e/Tests/OrderFlowTests.cs`, which holds only placeholders and a TODO without an issue

**Checkpoint**: The list works on its own and can be demonstrated

---

## Phase 4: User Story 2 - View a restaurant and its menu (Priority: P2)

**Goal**: A visitor reads a restaurant's details and menu

**Independent Test**: Open a sample restaurant by its direct link and check its details, sections, prices and unavailable items

### Tests for User Story 2

- [X] T033 [P] [US2] Write `GetRestaurantTests.cs` in `backend/tests/Methy.Services.Catalog.IntegrationTests/`: details and hours with Monday first, sections and items in order, unavailable items included, inactive items and sections without active items left out, an empty menu, and 404 for unknown and inactive restaurants
- [X] T034 [P] [US2] Add a malformed restaurant id, which gives 400 with a message for `restaurantId` under `errors`, to `backend/tests/Methy.Services.Catalog.Tests/RestaurantValidationTests.cs`
- [X] T035 [P] [US2] Write `restaurant.page.spec.ts` in `app/features/restaurants/`: prices such as ₹1,250.00, food type and "Unavailable" in text, a closed restaurant still showing its menu, the empty menu message, and hours for all seven days, including closed days, periods ending the next day, and 24 hours

### Implementation for User Story 2

- [X] T036 [US2] Create `Catalog/Restaurants/GetRestaurant.cs` with the endpoint and response types from `api/catalog-service.openapi.yml`, checking the id as described in R4, and map it in `Catalog/Program.cs` (R3, R4)
- [X] T037 [US2] Add the restaurant and menu types to `app/features/restaurants/restaurant.models.ts`
- [X] T038 [US2] Build `app/features/restaurants/restaurant.page.ts`, `.html` and `.scss`, and add the `restaurants/:id` route to `app/app.routes.ts`
- [X] T039 [US2] Add to `e2e/Tests/BrowseRestaurantsTests.cs`: open a restaurant from the list in no more than two selections, and refresh its direct link

**Checkpoint**: Stories 1 and 2 both work

---

## Phase 5: User Story 3 - Understand what is happening when something goes wrong (Priority: P3)

**Goal**: Slow, missing, limited and failing pages explain themselves and offer a next step

**Independent Test**: Trigger each state in turn and check the message and the way forward

### Tests for User Story 3

- [X] T040 [P] [US3] Write `RateLimitTests.cs` in `backend/tests/Methy.Gateway.Tests/`: 120 requests pass and the next gives 429 as Problem Details with `Retry-After`, the limit follows configuration, and `/health` is never limited
- [X] T041 [P] [US3] Write `request-status.spec.ts` in `app/shared/request-status/`: the message and action for each row of the state table in R11, no technical details shown, and changes announced to screen readers
- [X] T042 [P] [US3] Write `retry-once.spec.ts` in `app/shared/request-status/` with fake timers: waits for `Retry-After`, retries only once, allows a new retry after a success, and cancels when the page is left

### Implementation for User Story 3

- [X] T043 [US3] Add the fixed-window limit to the proxied routes in `Gateway/Program.cs`, with a `RateLimit` section in `Gateway/appsettings.json` (R6)
- [X] T044 [P] [US3] Create `app/shared/request-status/request-status.ts`, `.html` and `.scss` with the loading, not-found, "too many requests" and error states
- [X] T045 [P] [US3] Create `app/shared/request-status/retry-once.ts`
- [X] T046 [US3] Use both in `app/features/restaurants/restaurants.page.ts` and `app/features/restaurants/restaurant.page.ts`, and cover this in their spec files
- [X] T047 [US3] Update `e2e/Tests/AccessibilityTests.cs` to fake `/api` responses and check the list, the restaurant page and every state (loading, empty, not found, too many requests, error), including keyboard use of the paging and "Try again". It must pass with only the frontend running

**Checkpoint**: All three stories work

---

## Phase 6: Finish

- [ ] T048 [P] Change `load/gateway.js` to call the list and one restaurant, and update `load/README.md` with how to raise the request limit for a run
- [ ] T049 [P] Change `.github/workflows/zap.yml` to start Catalog and its database as well, with a raised request limit
- [ ] T050 [P] Measure 20 list and menu page loads in `e2e/Tests/BrowseRestaurantsTests.cs` and check that 95% show content within 1 second (SC-002)
- [ ] T051 [P] Add the new requests to `postman/methy-catalog.postman_collection.json` and `postman/methy-gateway.postman_collection.json`
- [ ] T052 [P] Update `README.md`, `CONTRIBUTING.md`, `api/README.md`, `docs/architecture/folder-structure.md` and `app/features/restaurants/README.md`: the Catalog database, the new password, Docker for integration tests, and what is built. Remove search, filters and ratings from the feature README
- [ ] T053 Run every command under "Code Quality Gates" in `CONTRIBUTING.md` and fix what fails
- [ ] T054 Go through `specs/002-browse-restaurants/quickstart.md` from an empty environment, including the trace and repeated sample data checks, and fix what fails

---

## Dependencies and order

- **Setup → Foundation → stories → Finish**.
- **Story 1** needs only the foundation.
- **Story 2** needs T028 from story 1, for the opening rule, and T030, which T037 extends. It can otherwise be tested on its own through a direct link.
- **Story 3** needs both pages for T046 and T047. Its gateway limit (T040, T043) needs only the foundation.
- **Inside the foundation**: T006 → T007. T008 to T010 → T011 → T012 → T013 → T016 → T017 → T018. T014 and T015 come before T017. T007 → T019 → T020. T021 needs T013 and T015.
- **Inside a story**: tests first, then the service, then the app, then end-to-end tests.

## Parallel examples

```text
Foundation:  T008, T009, T010      then T014, T015
Story 1:     T024, T025, T026, T027
Story 2:     T033, T034, T035
Story 3:     T040, T041, T042      then T044, T045
Finish:      T048, T049, T050, T051, T052
```

## Implementation strategy

1. **MVP**: Setup, Foundation and Story 1 (T001 to T032). Stop and check the list on its own.
2. Add Story 2 and check it.
3. Add Story 3 and check it.
4. Finish, then open the pull request. Do not merge before phase 6: the weekly ZAP scan and the load test need T048 and T049.

Commit after each task or small group, using the format in `CONTRIBUTING.md`.
