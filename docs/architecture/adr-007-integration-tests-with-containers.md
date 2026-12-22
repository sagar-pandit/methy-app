# ADR-007: Integration tests with containers

**Status**: Accepted (2026-12-22)

## Context

The riskiest code depends on real SQL Server and RabbitMQ behaviour: `rowversion` conflicts, outbox
row locks, unique constraints, publisher confirms and broker outages. Mocks cannot show that these
work. The constitution used to ban external services in all tests.

## Decision

- Unit tests use no external services and run without Docker.
- Integration tests use Testcontainers to start their own SQL Server and RabbitMQ, and remove them
  afterwards.
- Integration tests live in separate `*.IntegrationTests` projects, so unit tests stay fast.
- Tests never use a shared, remote or already running service.
- Payment uses the mock provider, and deadlines are tested by moving a fake `TimeProvider`.

## Alternatives

- **Mocks only**: fast, but would miss the failures this design is built to handle.
- **EF Core in-memory provider**: Microsoft
  [strongly discourages it](https://learn.microsoft.com/ef/core/testing/choosing-a-testing-strategy)
  for testing.
- **SQLite**: does not behave like SQL Server for locks and `rowversion`.
- **The Docker Compose stack**: tests would share state and depend on what is already running.

## Consequences

- Integration tests need Docker locally and in CI, and take longer to start.
- Containers are shared within a test run, so each test must use its own data.
- Everything still runs locally at no cost.
