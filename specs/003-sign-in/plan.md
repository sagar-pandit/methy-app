# Implementation Plan: Sign In

**Branch**: `feature/003-sign-in` | **Date**: 2026-12-25 | **Spec**: [spec.md](./spec.md)

## Summary

Users sign in, register and sign out. Keycloak holds accounts, passwords and roles. The gateway becomes a backend for the browser: it keeps the tokens in Redis, gives the browser only a session cookie, protects against forged requests and passes a token to services. Ordering checks that token itself and answers one protected request, `GET /api/v1/me`. The gateway also serves the Angular app, and everything a user reaches moves to HTTPS.

The reasons for each choice are in [research.md](./research.md).

## Technical Context

**Language/Version**: C# on .NET 10, TypeScript 6.0 with Angular 22.3

**Primary Dependencies**: New: `Microsoft.AspNetCore.Authentication.OpenIdConnect` and `.JwtBearer`, `Microsoft.Extensions.Caching.StackExchangeRedis` and `Microsoft.AspNetCore.DataProtection.StackExchangeRedis` (all 10.0.16), Keycloak 26.8.4, Redis 8.6. Existing: YARP 2.3.0, Angular Material 22.3

**Storage**: SQL Server 2022, new database `methi_keycloak` with its own login. Redis for sessions and cookie keys. Methi stores no accounts itself

**Testing**: xUnit v3, Testcontainers.Keycloak and Testcontainers.Redis 4.17.0, TimeProvider.Testing, Vitest, Playwright with axe

**Target Platform**: Linux containers in Docker Compose, and current desktop and mobile browsers. Kubernetes is out of scope

**Project Type**: Web application with microservices

**Performance Goals**: 95% of protected pages show content within 1 second, with one user on the local stack

**Constraints**: Runs locally at no cost. No calls between services. No token the services accept ever reaches the browser. No secret or key in the repository. Published ports listen on this machine only

**Scale/Scope**: 4 roles, 5 sample accounts, 5 new endpoints. Sessions live outside the gateway so that it can run as several copies. Full load is proven in build step 5

## Constitution Check

_Checked before research and again after the design._

| Principle              | Result | How the plan meets it                                                                                                                 |
| ---------------------- | ------ | ------------------------------------------------------------------------------------------------------------------------------------- |
| I. Learning First      | Pass   | Teaches OpenID Connect, sessions, token renewal, CSRF and TLS. Token renewal is written by hand for that reason                       |
| II. Simplicity         | Pass   | No user database, no custom Keycloak theme or extension, no state library. Server role rules are added only when an endpoint needs one |
| III. Tests             | Pass   | Unit tests need no services. Integration tests start their own Keycloak and Redis                                                     |
| IV. Contract-First     | Pass   | OpenAPI and identity contracts come before code. The browser uses the gateway, and Keycloak's sign-in pages as the design shows       |
| V. Security by Default | Pass   | HTTPS for all user traffic. Internal traffic stays plain, which the amendment in this feature allows. Secrets are generated locally   |
| VI. Observable Systems | Pass   | Sign-ins and refusals are logged and counted. Keycloak records failed passwords                                                       |
| VII. Local-First       | Pass   | Keycloak and Redis run in local containers                                                                                            |

The result was the same after the design.

**Amendment**: the plain-HTTP exception in Principle V is replaced at the end of the foundation, once HTTPS works and before any sign-in code is merged (FR-018). Proposed wording, as version 2.3.0:

> HTTPS MUST be enforced for all traffic between users and the system, including sign-in pages. Traffic between the system's own parts inside the local stack MAY be unencrypted, and MUST NOT be reachable from other machines.

## Project Structure

### Documentation (this feature)

```text
specs/003-sign-in/
├── spec.md
├── plan.md              # This file
├── research.md          # Decisions and reasons
├── data-model.md        # Accounts, roles, sessions, cookies and tokens
├── quickstart.md        # How to check the finished feature
├── contracts/           # OpenAPI files, identity settings and app pages
├── checklists/
└── tasks.md             # Created by /speckit-tasks
```

### Source Code (repository root)

```text
api/
├── gateway.openapi.yml                    # Changed: from contracts/
└── ordering-service.openapi.yml           # Changed: from contracts/

backend/
├── src/
│   ├── Methi.Shared/                      # Changed: JWT validation for services
│   ├── Methi.Gateway/                     # Changed: serves the app, HTTPS
│   │   ├── Auth/                          # New: sign-in, session store, renewal, CSRF, endpoints
│   │   └── Dockerfile                     # Changed: also builds the Angular app
│   └── Methi.Services.Ordering/           # Changed: validates tokens, GET /api/v1/me
└── tests/
    ├── Methi.Shared.Tests/                # Changed: forged, expired and wrong-audience tokens
    ├── Methi.Gateway.Tests/               # Changed: sessions, CSRF, return address, redirects
    ├── Methi.Gateway.IntegrationTests/    # New: real Keycloak and Redis
    └── Methi.Services.Ordering.Tests/     # Changed

frontend/methi-app/
├── angular.json, proxy.conf.json          # Changed: HTTPS dev server, /auth proxied, CSP-safe build
└── src/app/
    ├── core/auth/                         # New: session service, guards, 401 handling
    ├── core/guards/, core/interceptors/   # Removed: read a token from browser storage
    ├── shared/header/                     # New: sign in, sign out, links by role
    ├── shared/no-access/, shared/sign-in-problem/   # New pages
    └── features/profile/                  # Changed: account page

e2e/Tests/
├── SignInTests.cs, RegistrationTests.cs # New
├── AccessTests.cs, SessionTests.cs      # New
├── LocalStack.cs                        # New: addresses and test settings
├── AccessibilityTests.cs                  # Changed: HTTPS, new pages, Keycloak pages
└── BrowseRestaurantsTests.cs              # Changed: goes through the gateway over HTTPS

infra/docker/
├── docker-compose.yml, .override.yml      # Changed: keycloak, redis-session, HTTPS, loopback ports
├── keycloak/methi-realm.json              # New: from contracts/identity.md
├── certs/                                 # New, not committed
└── sql/init.sql                           # Changed: Keycloak database and login

scripts/setup-sign-in.ps1                  # New: certificate and local secrets
load/gateway.js                            # Changed: HTTPS
.github/workflows/                         # Changed: build.yml, docker.yml, zap.yml
.env.example, .gitignore                   # Changed
```

**Structure Decision**: Keep the existing layout and add one integration test project for the gateway, as ADR-007 requires. Sign-in code in the gateway sits together in `Auth/`.

## Build Order

1. **Contracts**: copy the OpenAPI files into `api/`.
2. **Foundation**: setup script, Keycloak with its database and realm, Redis, HTTPS, and the gateway serving the app. Check the standard sign-in pages with axe here, before anything depends on them. Then amend the constitution.
3. **Story 1**: sign in, session, sign out, `/api/v1/me` in Ordering, header and account page.
4. **Story 2**: registration.
5. **Story 3**: role guards, no-access page, CSRF and token refusals.
6. **Story 4**: renewal, time limits, ended and unavailable sessions.
7. **Finish**: end-to-end, accessibility, load and ZAP over HTTPS, and documentation (README, CONTRIBUTING, folder structure, `api/README.md`, Postman).

## Risks

| Risk                                                                              | Handling                                                                                                    |
| --------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------- |
| Keycloak's standard pages may fail an axe rule, and a custom theme is out of scope | Test them first. If they fail, bring the choice back to you: a small override, or a recorded exception     |
| Keycloak is reached by one address from the browser and another inside Docker      | Fix the public address in Keycloak and check the token issuer against it. An integration test covers it     |
| The exported certificate key cannot be read inside Linux containers                | The setup script sets its file permissions, and CI runs the same script                                     |
| Compose now needs secrets that have no default                                     | The setup script writes them, and each missing value stops Compose with a message that names the script     |
| ZAP fails on warnings and now reaches new endpoints and headers                    | Run it before merging, not only on its weekly schedule                                                      |
| The Kubernetes files do not get the settings the gateway now requires              | Out of scope (issue #86). Note it on the issue                                                              |

## Not in This Plan

- **Kubernetes**: see [issue #86](https://github.com/sagar-pandit/methi-app/issues/86).
- **Driver client sign-in**: the gateway removes any `Authorization` header from outside until the delivery feature.
- **Ownership checks**: no data with an owner exists yet.

## Complexity Tracking

| Deviation                                               | Why needed                                            | Simpler alternative rejected because                                  |
| ------------------------------------------------------- | ----------------------------------------------------- | --------------------------------------------------------------------- |
| Keycloak creates and updates its own tables at startup | It is a third-party product that manages its schema   | Running its migrations by hand adds steps and nothing to learn from   |
