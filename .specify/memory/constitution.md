# Methy Constitution

## Core Principles

### I. Learning First (NON-NEGOTIABLE)

Every implementation decision MUST prioritize understanding over optimization. Code MUST serve as both functional software and educational reference. Pattern adoption MUST be justified by learning value, not production necessity. Scale patterns (replicas, caching, autoscaling, load tests) are allowed
when they serve the stated load target of 1,000 visitors per minute, recorded in
`docs/architecture/target-architecture.md`. Over-engineering for unstated or hypothetical scale is
prohibited. Features exist to teach, not to ship.

**Rationale**: This is a learning project. If a decision does not advance skill development, it does not belong here.

### II. Simplicity & Clarity

All code MUST be readable without extensive comments. Choose clarity over cleverness in every case. YAGNI (You Aren't Gonna Need It) applies strictly—implement only what the current phase requires. Abstractions MUST be introduced only when concrete duplication exists (Rule of Three). Method/function length SHOULD stay under 20 lines; classes under 200 lines.

**Rationale**: Complex code obscures learning. Simple code teaches by being self-evident.

### III. Test-Driven Quality

Tests MUST accompany all new code. Minimum 70% code coverage across the codebase. Backend: XUnit for unit and integration tests. Frontend: Vitest for unit tests, Playwright/Cypress for E2E. Unit tests MUST run without external services (use mocks/test doubles). Integration tests MAY use real dependencies in disposable local containers that the tests start and remove themselves (Testcontainers); they MUST NOT depend on shared, remote or already running services. E2E and load tests run against the local stack. CI pipeline MUST fail on test failures—no exceptions.

**Rationale**: Tests provide immediate feedback, catch regressions, and document expected behavior. They are the safety net that enables confident refactoring.

### IV. Contract-First Design

Every interface MUST have a documented contract before implementation begins: OpenAPI for REST,
AsyncAPI for RabbitMQ messages and SignalR. Frontend and backend MUST communicate only through the
gateway, using REST and, for live updates, SignalR. Services MUST communicate with each other only
through RabbitMQ commands and events, never by direct call. API versioning strategy MUST be
established and followed. Breaking changes MUST be communicated through version increments. All
endpoints and message handlers MUST validate their input.

**Rationale**: Contracts decouple the frontend and the services, enable parallel work, and enforce
clear service boundaries.

### V. Security by Default

Secrets MUST NEVER be committed to version control—use dotnet user-secrets, .env files (gitignored), or GitHub Secrets. All inputs MUST be validated at system boundaries. JWT authentication MUST be implemented for all protected endpoints. Browsers are the one exception at the edge: they hold an HTTP-only session cookie with the gateway, which forwards a JWT to services. HTTPS MUST be enforced, with one temporary exception: the local stack MAY use plain HTTP until `003-sign-in`, which MUST enforce HTTPS. While the exception lasts, services MUST serve only public data, with no sign-in, cookies or personal data. SQL injection, XSS, and CSRF protections are mandatory. Dependencies MUST be kept updated to patch known vulnerabilities.

**Rationale**: Security is not a feature to add later; it is a discipline from day one. Insecure patterns in learning code become insecure habits in production.

### VI. Observable Systems

All services MUST implement structured logging via .NET ILogger with Serilog. Distributed tracing MUST be enabled across microservice boundaries (Jaeger). Health check endpoints MUST exist for every service. Prometheus metrics MUST be exposed for key operations. Errors MUST be logged with sufficient context for debugging without reproducing.

**Rationale**: Observability skills are critical for production systems. Building them from the start ensures they are learned thoroughly, not bolted on.

### VII. Local-First Development (NON-NEGOTIABLE)

All development MUST run on local infrastructure with zero cloud costs. Azure services are DEFERRED until post-AZ-900 certification. Local equivalents MUST be used: Minikube (Kubernetes), RabbitMQ (messaging), SQL Server Developer (database), Docker Hub (registry), Grafana/Prometheus/Jaeger (monitoring). No feature or task may require Azure spending. Hosted CI checks (GitHub Actions, SonarQube Cloud) are allowed while they are free for this public repository; building, running and testing the app MUST NOT depend on them. Cloud integration is reserved for optional future Phase 9+.

**Rationale**: Azure budget ($50/month) is dedicated to AZ-900 certification. Local tools provide identical learning outcomes at zero cost with skills that transfer directly to any cloud platform.

## Technology Stack

**Frontend**: Angular 22 + Angular Material (Material Design 3)
- State management: Angular Signals (primary); NgRx only if justified
- Testing: Vitest (unit), Playwright/Cypress (E2E)
- Build: Angular CLI, TypeScript strict mode

**Backend**: .NET 10 LTS (ASP.NET Core Web API)
- ORM: Entity Framework Core
- Testing: XUnit
- Gateway/BFF: YARP
- Identity: Keycloak (local)
- Live updates: SignalR
- Messaging client: RabbitMQ.Client with our own outbox and inbox (no MassTransit)
- Resilience: Polly (circuit breaker, retry)
- Logging: Serilog + ILogger

**Database**: SQL Server 2022 Developer Edition (local), one database and login per service

**Cache and backplane**: Redis (sessions and live data kept separate)

**Infrastructure** (all local):
- Docker Desktop + Docker Compose
- Minikube (Kubernetes)
- RabbitMQ (message broker)
- Gateway API or a maintained ingress controller (not community ingress-nginx)

**CI/CD**: GitHub Actions (free tier: 2000 minutes/month), SonarQube Cloud (code quality, free for public repositories)

**Observability**: Grafana + Prometheus + Jaeger (all containerized locally)

**IDE**: Visual Studio Code + GitHub Copilot (Speckit)

## Development Workflow

**Version Control**:
- Git + GitHub with feature branch workflow
- Branch naming: `feature/[description]`, `fix/[description]`, `docs/[description]`
- Commits MUST be atomic with descriptive messages (conventional commits preferred)
- No force-pushing to main branch

**Code Quality Gates**:
- All tests MUST pass before merge
- Linting MUST pass (ESLint for Angular, Roslyn analyzers for .NET)
- OpenAPI and AsyncAPI documentation MUST be current
- No TODO items in merged code without linked issue

**Phase Progression**:
- Each implementation phase MUST complete its deliverables before advancing
- Phase completion MUST include documentation update
- Architecture decisions MUST be recorded (ADRs)

**Docker & Containers**:
- Every microservice MUST have a Dockerfile
- docker-compose.yml MUST bring up the full local environment
- Container images MUST use multi-stage builds for minimal size
- Health checks MUST be defined in Docker configuration

## Governance

This constitution supersedes all ad-hoc decisions. Any development practice, tool choice, or architectural decision MUST align with these principles. Conflicts are resolved by referencing principles in priority order (I through VII).

**Amendment Process**:
1. Propose change with rationale and impact assessment
2. Evaluate against learning objectives and project constraints
3. Document amendment with version increment
4. Update affected templates and documentation

**Versioning Policy**:
- MAJOR: Principle removal, redefinition, or backward-incompatible governance change
- MINOR: New principle, materially expanded guidance, or new section
- PATCH: Clarifications, wording improvements, non-semantic refinements

**Compliance**:
- All code reviews MUST verify principle adherence
- Plan template Constitution Check MUST reference active principles
- Complexity MUST be justified against Principle II (Simplicity)
- Cloud resource usage MUST be justified against Principle VII (Local-First)

**Version**: 2.2.0 | **Ratified**: 2026-04-30 | **Last Amended**: 2026-12-24
