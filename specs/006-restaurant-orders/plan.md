# Implementation Plan: Restaurant Order Handling

**Branch**: `claude/ecstatic-lamport-q7t3ja` | **Date**: 2026-12-26 | **Spec**: [spec.md](./spec.md)

## Summary

Staff of a restaurant accept or reject waiting orders and mark them ready; admins link staff to
restaurants. Accepting captures the held money. Catalog owns staff links and publishes
`StaffChanged`; Ordering keeps a copy, owns every order state and asks Payment to capture by
message. Payment does the capture in its existing worker. Decisions are in
[research.md](./research.md).

## Technical Context

**Language/Version**: C# on .NET 10; TypeScript with Angular 22

**Primary Dependencies**: ASP.NET Core minimal APIs, EF Core 10, RabbitMQ.Client with the existing
outbox and inbox, YARP, Keycloak. No new dependency.

**Storage**: SQL Server 2022, one database per service (Catalog, Ordering, Payment)

**Testing**: xUnit, Testcontainers, Vitest, Playwright accessibility tests

**Target Platform**: Local Docker Compose stack

**Project Type**: Microservices web application

**Performance Goals**: 95% of accepted orders preparing within 5 seconds (SC-002); staff link
changes apply within 10 seconds (SC-005)

**Constraints**: Money taken at most once; no preparation before capture; services talk only by
message

**Scale/Scope**: The project's load target of 1,000 visitors per minute; a few staff per restaurant

## Constitution Check

| Principle | How the plan meets it | Result |
|---|---|---|
| I Learning first | Teaches the capture step of the saga, unknown outcomes and role plus resource checks | Pass |
| II Simplicity | Extends existing handlers, worker and admin patterns; no new service or library | Pass |
| III Tests | Tests with every task; containers for integration tests; coverage stays at 70% or more | Pass |
| IV Contract first | OpenAPI and AsyncAPI updated before code; versions bumped; input validated | Pass |
| V Security | Staff need the role and an active link; other restaurants' orders are 404; no address, phone or token in staff answers or logs | Pass |
| VI Observable | Structured logs and counters for answers, captures and overdue captures | Pass |
| VII Local first | Mock provider; nothing paid or hosted | Pass |

Re-checked after design: unchanged. No violations to justify.

## Project Structure

### Documentation (this feature)

```text
specs/006-restaurant-orders/
├── brief.md, spec.md, plan.md, research.md, data-model.md, quickstart.md
├── contracts/           # catalog and ordering paths, changes.md
└── tasks.md             # made by /speckit-tasks
```

### Source code (what changes)

```text
api/                                  catalog, ordering, gateway OpenAPI; messaging AsyncAPI
backend/src/Methi.Messaging/          Contracts: staff, capture and order messages; Rabbit/Topology.cs
backend/src/Methi.Services.Catalog/   Staff/, Administration/ManageStaff.cs, Publishing, migration
backend/src/Methi.Services.Ordering/  StaffOrders/ (copy, handler, endpoints), Orders/, migration
backend/src/Methi.Services.Payment/   Payments/, Provider/, migration
backend/src/Methi.Gateway/            appsettings.json: route /api/v1/staff
backend/tests/                        the matching test projects, and Methi.Saga.IntegrationTests
frontend/methi-app/src/app/features/orders/   new states and reasons
infra/docker/                         realm: fixed id for the sample staff user; sample staff link
e2e/Tests/                            accessibility cases for the new states
```

**Structure Decision**: The existing microservice and feature folders. Staff request handling gets
its own folder in Ordering so customer and staff views stay apart.

## Order of work

1. Contracts.
2. Messages and queue bindings (a published message with no bound queue is never sent).
3. Staff links: Catalog, then Ordering's copy.
4. Staff order queue.
5. Reject, accept, capture in Payment, and capture results in Ordering.
6. Mark ready.
7. Customer pages, sample data, docs.
