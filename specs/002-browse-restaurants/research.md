# Research: Browse Restaurants and Menus

Decisions for [plan.md](./plan.md). Items marked **Tested** were tried in a throwaway project on 2026-12-24 with the versions listed here.

## 1. Working out open or closed

**Decision**: Store weekly opening periods as day, opening time and closing time. Write the rule once, as an expression over an opening period, and use it inside the database query for both the sort order and the returned status.

A period applies now if either is true:

- It is for today, it has started, and it has not closed yet or it closes tomorrow.
- It is for yesterday, it runs past midnight, and its closing time has not passed.

A period runs past midnight when its closing time is not later than its opening time. Equal times therefore mean 24 hours.

**Rationale**: Open restaurants must come first across all pages, so the database has to know the status before it cuts a page. One rule cannot disagree with itself, and it can be unit tested without a database. **Tested**: EF Core uses the one rule for both the status and the sort, in a single SQL query, and the same rule runs in memory for unit tests.

**Alternatives considered**:

- Load every restaurant and sort in memory: simple, but reads the whole table for every request.
- A stored "is open" column updated by a background job: can be out of date and adds a job to run.
- Write the rule once in SQL and once in C#: two copies can drift apart.

## 2. India time

**Decision**: Read the time from `TimeProvider` and convert it to `Asia/Kolkata`. The service returns the status, and the app never works it out itself.

**Rationale**: Tests can set the clock, as the target design requires. The visitor's device time cannot affect the result.

**Alternatives considered**: A time zone per restaurant was rejected in the spec clarifications. SQL Server's own clock cannot be controlled in tests.

## 3. API shape

**Decision**: Two read-only endpoints, `GET /api/v1/restaurants` and `GET /api/v1/restaurants/{restaurantId}`. The second includes the menu. Paging uses `page` and `pageSize`, and the response includes `totalCount`.

**Rationale**: One request per screen means one loading state and one error state, and uses less of the visitor's request limit. Page numbers match the spec and make shareable links.

**Alternatives considered**:

- A separate menu endpoint: two requests for one screen, with partial failures to handle.
- Cursor paging: better for very large lists, but the sort depends on the current time and visitors need to go back.

## 4. Validation and error format

**Decision**: Use the validation built into .NET 10 minimal APIs, and return every error as Problem Details (`application/problem+json`). Set this up in `Methy.Shared` so every service behaves the same.

- `page` must be 1 to 10,000 and `pageSize` 1 to 50.
- The restaurant reference is a GUID. The endpoint reads it as text and checks it, so that a malformed one returns 400 with a message for `restaurantId`. A route constraint would answer 404, and automatic conversion returns a 400 without a reason.
- `ThrowOnBadRequest` is turned off, so Development returns the same 400 as Production.

**Rationale**: No extra package. The body carries a `traceId` and no internal details. **Tested**: out-of-range and malformed values return 400.

**Alternatives considered**: FluentValidation adds a dependency for three simple rules.

## 5. Gateway routing

**Decision**: YARP `2.3.0`, set up from configuration. One route sends `/api/v1/restaurants/{**rest}` to Catalog with the path unchanged and a 10-second timeout.

**Rationale**: The approved design names YARP, and a new service needs only configuration. **Tested**: a stopped service gives a 502 with a Problem Details body.

**Problem found**: security headers appear twice on proxied responses, because Catalog and the gateway both add them. **Tested**: `X-Content-Type-Options: nosniff` was returned twice. The shared code must set them just before the response starts (`Response.OnStarting`), which replaces the copy from Catalog. A gateway test must check for exactly one value.

## 6. Request limit

**Decision**: The rate limiter built into ASP.NET Core, on proxied routes only. A fixed window of 120 requests per 60 seconds for each network address, both values configurable. A rejected request gets 429 with `Retry-After` in seconds.

**Rationale**: 120 is twice the 60 requests a minute that the spec says must never be limited. Health and metrics are not limited, so probes keep working. **Tested**: `Retry-After` is returned.

**Accepted limits**:

- Each gateway replica counts separately. This matters only when load tests run several replicas.
- Through the development proxy or Docker, local visitors can share one address.
- Forwarded address headers are not trusted, because nothing sets them reliably yet. This must change before the gateway runs behind an ingress, or all visitors would share one limit.

**Alternatives considered**: A shared limit in Redis is exact across replicas, but Redis is not needed until sign-in. A sliding window is smoother but harder to explain.

## 7. Database and access

**Decision**: EF Core `10.0.16` with SQL Server. Catalog gets its own database, `methy_catalog`, and its own login. The login can only read, because this feature only reads.

**Rationale**: Follows ADR-005. EF Core 10 matches .NET 10; EF Core 11 is available but does not match the LTS runtime. Endpoints use the `DbContext` directly, because a repository layer would only repeat it.

**Alternatives considered**: Keeping the shared `methy` database and `sa` login goes against the approved design.

## 8. Migrations

**Decision**: A `migrate` stage in the Catalog Dockerfile builds an EF Core migration bundle. A one-shot `catalog-migrate` container runs it before Catalog starts, with the administrator login.

**Rationale**: The target design says migrations never run at service startup. The bundle needs no SDK, and the service login needs no right to change tables.

**Alternatives considered**: `Database.Migrate()` at startup is banned by the design. Running `dotnet ef` by hand is easy to forget.

## 9. Sample data

**Decision**: One SQL script with fixed ids that inserts only what is missing. A one-shot `catalog-seed` container runs it after the migration, and `scripts/seed-db.ps1` runs the same container.

It holds 50 active restaurants, which is three pages. Some are open 24 hours and some have no opening hours, so both statuses are visible at any time of day.

**Rationale**: Sample data stays out of the service code, and running it twice changes nothing.

**Alternatives considered**: Seeding from the service mixes sample data into production code. EF Core `HasData` puts sample data into migrations, which would then run everywhere.

## 10. How the app reaches the gateway

**Decision**: The app calls relative `/api/v1/...` addresses. During development, the Angular dev server forwards `/api` to the gateway on port 5000.

**Rationale**: The browser sees one origin, as in the target design, so no CORS rules are needed and `Retry-After` is readable. The gateway serving the built app is left to `003-sign-in`, where one origin becomes a security need.

**Alternatives considered**: Calling `http://localhost:5000` directly needs CORS rules that would later be removed.

## 11. App data and states

**Decision**: `httpResource` loads data into signals. One shared component shows the loading, not-found, "too many requests" and error states, and one shared function handles the single automatic retry. The page number lives in the address, as `/restaurants?page=2`.

| Response             | State                                   |
| -------------------- | --------------------------------------- |
| Waiting              | Loading                                 |
| 200 with no items    | Empty, shown by the page itself         |
| 400 or 404           | Not found, with a way back to the list  |
| 429                  | Too many requests, retry after the wait |
| Anything else, or no connection | Error, with a "Try again" button |

**Rationale**: The constitution prefers signals. `httpResource` has been a public API since Angular 22.0, checked in the installed 22.3.4 package. The retry is not an HTTP interceptor, because the visitor must see the message during the wait.

**Alternatives considered**: NgRx is too much for two read-only screens.

## 12. Price format

**Decision**: Store prices as `decimal(10,2)`, send them as JSON numbers in rupees, and format them in the app with the `en-IN` locale, for example ₹1,250.00.

**Rationale**: Decimal is exact in SQL Server and .NET, and the app only displays prices. Payments can convert to paise when a provider needs it.

**Alternatives considered**: Whole paise everywhere is also exact, but harder to read in sample data and contracts.

## 13. Tests

**Decision**:

- **Unit tests**: the opening rule, validation, and the gateway against a small fake Catalog. No Docker.
- **Integration tests**: a new `Methy.Services.Catalog.IntegrationTests` project using `Testcontainers.MsSql` `4.17.0`. It runs the real migrations and the real sample data script.
- **App tests**: Vitest for pages, states and the retry.
- **End-to-end tests**: Playwright against the local stack. The accessibility tests fake the API responses, because their CI job runs only the frontend.

**Rationale**: Follows ADR-007. `Microsoft.Extensions.TimeProvider.Testing` supplies the fake clock.
