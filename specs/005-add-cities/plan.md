# Implementation Plan: Cities

**Branch**: `claude/ecstatic-lamport-q7t3ja` | **Date**: 2026-12-26 | **Spec**: [spec.md](./spec.md)

## Summary

Cities become records in Catalog, each with a name and optional alternative names. Every restaurant
refers to one. Visitors list cities and a city's restaurants. Ordering receives the city's names in
the restaurant message it already copies, and refuses a delivery city that is not one of them.
Reasons for each choice are in [research.md](./research.md).

## Technical Context

**Language/Version**: C# on .NET 10. TypeScript with Angular 22 for one message

**Primary Dependencies**: No new packages

**Storage**: SQL Server 2022. `methi_catalog` gains `Cities` and `CityNames`; `methi_ordering` gains
one column

**Testing**: xUnit v3, Testcontainers, Vitest, Playwright

**Target Platform**: Linux containers in Docker Compose. Kubernetes stays as it is (issue #86)

**Project Type**: Web application with microservices

**Performance Goals**: 95% of city requests within 1 second locally (SC-002)

**Constraints**: No breaking change to `v1`. Existing data is upgraded without manual steps

**Scale/Scope**: 11 cities, about 50 restaurants

## Constitution Check

| Principle | Result |
|---|---|
| I Learning First | Pass: a data migration, API versioning and a compatible message change |
| II Simplicity | Pass: no new service, package or message |
| III Tests | Pass: tests come with each change |
| IV Contract-First | Pass: `api/` is updated before code. Inputs are validated. `v2` marks the breaking list change |
| V Security | Pass: city changes need the admin role; browsing stays public and rate limited |
| VI Observable | Pass: existing logging, tracing and health checks cover the new endpoints |
| VII Local-First | Pass: nothing new to run |

Rechecked after design: no violations.

## Project Structure

### Documentation (this feature)

```text
specs/005-add-cities/
├── spec.md, plan.md, research.md, data-model.md, quickstart.md
├── contracts/
└── tasks.md          # from /speckit-tasks
```

### Source Code (repository root)

```text
api/                                  contracts, updated first
backend/src/
  Methi.Services.Catalog/
    Cities/                           new: City, CityName, ListCities
    Restaurants/                      Restaurant, ListRestaurants (v1 and v2), GetRestaurant
    Administration/                   Admin, new ManageCities, ChangeOpeningHours
    Publishing/MenuSnapshots.cs       city name and alternative names
    Data/                             configuration and migration
  Methi.Messaging/Contracts/MenuMessages.cs
  Methi.Services.Ordering/            MenuCopy/, Data/ migration, Orders/CheckoutRules.cs, PlaceOrder.cs
  Methi.Gateway/appsettings.json      two public routes
frontend/methi-app/src/app/features/checkout/refusal.ts
infra/docker/sql/catalog-sample-data.sql
e2e/Tests/OrderingTests.cs
backend/tests/                        Catalog, Ordering, Gateway and Messaging tests
```

**Structure Decision**: the existing layout. Only `Catalog/Cities/` is new.

## Build Order

1. Contracts in `api/`
2. Catalog data: entities, migration, sample data
3. Story 1: city list and `v2` restaurant list, gateway routes
4. Story 2: message field, Ordering copy, checkout rule, checkout message
5. Story 3: admin endpoints

## Complexity Tracking

None.
