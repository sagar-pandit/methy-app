# Implementation Plan: Restaurant and Menu Management

**Branch**: `feature/007-restaurant-menu-management` | **Date**: 2026-12-26 | **Spec**: [spec.md](./spec.md)

## Summary

Administrators add, change, activate and list restaurants; administrators and linked staff manage
menus and opening hours. All of it is in Catalog, which already owns this data and the staff links.
Changes are published with the existing `RestaurantChanged` and `MenuChanged` messages, which
Ordering already handles. Both groups of requests share one set of menu handlers, limited to what
the caller may edit. Decisions are in [research.md](./research.md).

## Technical Context

**Language/Version**: C# on .NET 10

**Primary Dependencies**: ASP.NET Core minimal APIs with built-in validation, EF Core 10, the existing outbox, YARP. No new dependency.

**Storage**: SQL Server 2022, the Catalog database

**Testing**: xUnit, Testcontainers

**Target Platform**: Local Docker Compose stack

**Project Type**: Microservices web application

**Performance Goals**: 95% of changes apply to new orders within 10 seconds (SC-002)

**Constraints**: Nothing is deleted; an active restaurant is always in an active city; services talk only by message

**Scale/Scope**: The project's load target of 1,000 visitors per minute; management requests are rare beside it

## Constitution Check

| Principle | How the plan meets it | Result |
|---|---|---|
| I Learning first | Teaches role plus resource checks, database-backed uniqueness and guarding a rule that spans two records | Pass |
| II Simplicity | One set of menu handlers for both callers; no new service, message or library | Pass |
| III Tests | Tests with every story; containers for integration tests; coverage stays at 70% or more | Pass |
| IV Contract first | OpenAPI updated before code, versions bumped, input validated; messages are unchanged | Pass |
| V Security | Staff need the role and an active link; nothing may be edited until a caller's rights are set; other restaurants' records are 404 | Pass |
| VI Observable | Each change is logged with the account that made it, and counted | Pass |
| VII Local first | Nothing paid or hosted | Pass |

Re-checked after design: unchanged. No violations to justify.

## Project Structure

### Documentation (this feature)

```text
specs/007-restaurant-menu-management/
├── brief.md, spec.md, plan.md, research.md, data-model.md, quickstart.md
├── contracts/changes.md
└── tasks.md             # made by /speckit-tasks
```

### Source code (what changes)

```text
api/                                    catalog and gateway OpenAPI
backend/src/Methi.Services.Catalog/
├── Administration/                     admin routes, restaurants, shared saving and conflicts
├── Editing/                            who may edit what; menu sections, dishes, hours; the managed view
├── Staffing/                           staff routes and access
├── Restaurants/, Cities/, Data/        settable fields, indexes, row versions, migration
backend/src/Methi.Gateway/              appsettings.json: route /api/v1/staff/restaurant
backend/tests/                          Catalog unit and integration, gateway and saga tests
docs/, README.md, postman/              flow 03, build status, how to use it
```

**Structure Decision**: The existing Catalog service and its feature folders. `Editing/` holds what
administrators and staff share, so neither depends on the other.

## Order of work

1. Contracts.
2. Data: settable fields, indexes, row versions, migration; shared saving; the editor and access.
3. Opening a restaurant (admin): add, hours, sections, dishes, activate.
4. Staff menu, then staff hours, on the same handlers.
5. Changing and closing a restaurant; listing.
6. Order from a new restaurant across services; docs.
