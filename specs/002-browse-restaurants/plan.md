# Implementation Plan: Browse Restaurants and Menus

**Branch**: `feature/002-browse-restaurants` | **Date**: 2026-12-24 | **Spec**: [spec.md](./spec.md)

## Summary

Visitors browse a paged list of restaurants and open one to read its menu, without signing in. Catalog gets its own database and two read-only endpoints. The gateway routes to Catalog with YARP and limits requests per visitor. The Angular app gets a list page, a restaurant page, and shared loading, not-found, "too many requests" and error states. A sample data script supplies 50 active restaurants.

The reasons for each choice are in [research.md](./research.md).

## Technical Context

**Language/Version**: C# on .NET 10, TypeScript 6.0 with Angular 22.3

**Primary Dependencies**: New: EF Core SQL Server 10.0.16, its Design and health check packages, and YARP 2.3.0. Existing: Angular Material 22.3. Rate limiting and validation are built into ASP.NET Core

**Storage**: SQL Server 2022, new database `methy_catalog` with its own read-only login

**Testing**: xUnit v3, Testcontainers.MsSql 4.17.0, TimeProvider.Testing, Vitest, Playwright with axe

**Target Platform**: Linux containers in Docker Compose, and current desktop and mobile browsers

**Project Type**: Web application with microservices

**Performance Goals**: 95% of list and menu pages show content within 1 second, with one visitor on the local stack

**Constraints**: Runs locally at no cost. No calls between services. Migrations never run at service startup. The production app bundle stays within its current size limits

**Scale/Scope**: 50 sample restaurants, 2 endpoints, 2 pages. The 5,800 requests per second target is proven in build step 5

## Constitution Check

_Checked before research and again after the design._

| Principle              | Result | How the plan meets it                                                                                     |
| ---------------------- | ------ | --------------------------------------------------------------------------------------------------------- |
| I. Learning First      | Pass   | Teaches one full path: database, service, gateway and app                                                 |
| II. Simplicity         | Pass   | No repository layer, cache, Redis or state library. One rule decides open or closed                       |
| III. Tests             | Pass   | Unit, integration and end-to-end tests. Integration tests start their own containers                      |
| IV. Contract-First     | Pass   | Contracts are written and linted before any code. All input is validated                                  |
| V. Security by Default | Waiver | No HTTPS yet, see below. Sign-in does not apply to public pages. The Catalog login can only read          |
| VI. Observable Systems | Pass   | Uses the shared logs, traces and metrics. Adds a readiness check. Errors carry a trace id                 |
| VII. Local-First       | Pass   | Everything runs in local containers                                                                       |

The result was the same after the design, with one waiver to approve.

## Project Structure

### Documentation (this feature)

```text
specs/002-browse-restaurants/
├── spec.md
├── plan.md              # This file
├── research.md          # Decisions and reasons
├── data-model.md        # Tables, rules and sample data
├── quickstart.md        # How to check the finished feature
├── contracts/           # Proposed OpenAPI files and app pages
├── checklists/
└── tasks.md             # Created by /speckit-tasks
```

### Source Code (repository root)

```text
api/
├── catalog-service.openapi.yml            # Changed: from contracts/
└── gateway.openapi.yml                    # Changed: from contracts/

backend/
├── dotnet-tools.json                      # Changed: adds dotnet-ef
├── coverage.runsettings                   # Changed: leaves out generated migrations
├── src/
│   ├── Methy.Shared/                      # Changed: Problem Details, single security headers,
│   │                                      #   /health leaves out readiness checks
│   ├── Methy.Gateway/                     # Changed: YARP route, request limit
│   └── Methy.Services.Catalog/
│       ├── Dockerfile                     # Changed: adds the migrate stage
│       ├── Data/                          # New: DbContext, table setup, migrations
│       └── Restaurants/                   # New: entities, opening rule, endpoints, responses
└── tests/
    ├── Methy.Shared.Tests/                # Changed
    ├── Methy.Gateway.Tests/               # Changed: routing, limit, errors, headers
    ├── Methy.Services.Catalog.Tests/      # Changed: opening rule, validation
    └── Methy.Services.Catalog.IntegrationTests/   # New: real SQL Server

frontend/methy-app/
├── proxy.conf.json                        # New: sends /api to the gateway
├── angular.json                           # Changed: uses the proxy
└── src/app/
    ├── app.config.ts                      # Changed: Indian number format
    ├── app.routes.ts                      # Changed: adds restaurants/:id
    ├── shared/request-status/             # New: shared states and the single retry
    └── features/restaurants/              # Changed: list page, restaurant page, API types

e2e/Tests/
├── BrowseRestaurantsTests.cs              # New: replaces the placeholder in OrderFlowTests
└── AccessibilityTests.cs                  # Changed: restaurant pages in every state, with faked responses

infra/docker/
├── docker-compose.yml                     # Changed: catalog-migrate, catalog-seed, gateway address
├── docker-compose.override.yml            # Changed: Catalog uses its own login
└── sql/
    ├── init.sql                           # Changed: Catalog database and login
    └── catalog-sample-data.sql            # New

load/gateway.js                            # Changed: calls the restaurant endpoints
scripts/seed-db.ps1                        # Changed: runs catalog-seed
.env.example                               # Changed: CATALOG_DB_PASSWORD
.github/workflows/zap.yml                  # Changed: starts Catalog and its database too
```

**Structure Decision**: Keep the existing layout and add one integration test project, as ADR-007 requires. Inside Catalog, files are grouped by feature, not by technical layer.

## Build Order

1. **Contracts**: copy the two files into `api/`.
2. **Foundation**: shared errors, headers and health; Catalog database, login, migration and sample data; gateway route.
3. **Story 1**: opening rule, list endpoint, development proxy, list page.
4. **Story 2**: restaurant endpoint and page.
5. **Story 3**: request limit, shared states and automatic retry.
6. **Finish**: end-to-end, accessibility and load scripts, the ZAP workflow, and documentation (README, CONTRIBUTING, folder structure, the restaurants feature README, `api/README.md`, `load/README.md` and the Postman collections).

## Risks

| Risk                                                                                              | Handling                                                                                                  |
| ------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------- |
| The request limit blocks load tests and the ZAP scan, which send everything from one address       | Raise the limit through configuration for those runs only                                                 |
| ZAP fails on warnings, and today it starts only the gateway, so the new endpoints would return 502 | Start Catalog and its database in that workflow too                                                       |
| The accessibility job in CI has no backend                                                        | Fake the API responses in the browser                                                                     |
| Open and closed sample restaurants change with the time of day                                    | Include some that are always open and always closed, and use a fake clock in tests                        |
| Changes in `Methy.Shared` affect all six services                                                 | Do them first, with tests, and run the whole backend test suite                                           |

## Not in This Plan

- **Kubernetes**: the manifests have no database for Catalog, and `infra/k8s/ingress.yaml` sends traffic straight to services instead of through the gateway. That goes against the target design and needs its own change.
- **Gateway serving the built app**, and removing the old token code that reads `localStorage`: both belong to `003-sign-in`.

## Complexity Tracking

| Violation                           | Why Needed                                                                                                            | Simpler Alternative Rejected Because                                                                                                                 |
| ----------------------------------- | --------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------- |
| HTTPS is not enforced (Principle V) | The local stack runs on plain HTTP today. This feature carries only public data, with no sign-in, cookies or personal data | Setting up local certificates now adds work to every service without protecting anything yet. `003-sign-in` must add HTTPS, because it adds a session cookie |
