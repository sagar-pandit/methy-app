---
description: 'Task list for sign in'
---

# Tasks: Sign In

**Input**: Design documents from `specs/003-sign-in/`

**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md) (R1 to R15), [data-model.md](./data-model.md), [contracts/](./contracts/), [quickstart.md](./quickstart.md)

**Tests**: Included, because the constitution (Principle III) requires tests with all new code. In each story, write the tests first and see them fail.

**Organization**: Tasks are grouped by user story. Field rules are not repeated here: tasks cite them as `Entity.field` in [data-model.md](./data-model.md).

## Format: `[ID] [P?] [Story] Description`

- **[P]**: can run in parallel with its neighbours (different files, no unfinished dependency)
- **[Story]**: the user story in [spec.md](./spec.md) that the task belongs to

## Phase 1: Setup

**Purpose**: Contracts, packages, secrets and the new test project

- [X] T001 [P] Copy `specs/003-sign-in/contracts/gateway.openapi.yml` and `ordering-service.openapi.yml` over the files of the same name in `api/`, and lint them with `.spectral.yaml`
- [X] T002 [P] Add the four ASP.NET Core packages from [plan.md](./plan.md), `Testcontainers.Keycloak` and `Testcontainers.Redis` to `backend/Directory.Packages.props`
- [X] T003 [P] Add `infra/docker/certs/` to `.gitignore`, and add `KEYCLOAK_ADMIN_PASSWORD`, `KEYCLOAK_DB_PASSWORD`, `GATEWAY_CLIENT_SECRET`, `SESSION_REDIS_PASSWORD` and `SAMPLE_USER_PASSWORD`, all empty, to `.env.example` (purposes in `contracts/identity.md`)
- [X] T004 Create `scripts/setup-sign-in.ps1` (R10): trust the .NET development certificate; export it as `localhost.pem` and `localhost.key` to `infra/docker/certs/`, readable by containers on Linux; write each missing or empty secret into `infra/docker/.env` as a random value that meets SQL Server and `Account.password` rules, never overwriting one that is set; work without the trust step on a CI runner
- [X] T005 Call `scripts/setup-sign-in.ps1` from `scripts/setup.ps1`
- [X] T006 Create the xUnit project `backend/tests/Methy.Gateway.IntegrationTests/Methy.Gateway.IntegrationTests.csproj`, set up like `Methy.Services.Catalog.IntegrationTests`, and add it to `backend/Methy.slnx`

---

## Phase 2: Foundational

**Purpose**: Keycloak, Redis, HTTPS and one address. No user story can start before this is done, and all existing checks must pass at the end of it (FR-019, SC-007).

### Identity and session infrastructure

- [X] T007 [P] Add database `methy_keycloak` with `READ_COMMITTED_SNAPSHOT ON`, its login and its user with `db_owner` to `infra/docker/sql/init.sql`, safe to run again
- [X] T008 [P] Create `infra/docker/keycloak/methy-realm.json` with everything in `contracts/identity.md`, the sample accounts in `data-model.md`, and the rules for `Account.id`, `Account.email`, `Account.first name`, `Account.last name`, `Account.password`, `Account.roles` and `Account.enabled`. Secrets are `${VARIABLE}` placeholders
- [X] T009 Add `keycloak` (26.8.4, `start-dev --import-realm`, SQL Server, settings from R9 and R13, HTTPS on 8443, health check on port 9000) and `redis-session` (Redis 8.6, password, no published port, health check with `redis-cli ping`) to `infra/docker/docker-compose.yml`, pass `KEYCLOAK_DB_PASSWORD` to `sql-init`, make every new secret required with a message naming `scripts/setup-sign-in.ps1`, and bind every published port to `127.0.0.1` (R11)

### Test support and integration check of the realm

- [X] T010 Create `backend/tests/Methy.Gateway.Tests/GatewayFactory.cs`: a `WebApplicationFactory` with an HTTPS base address, in-memory distributed cache and temporary data protection keys, and move `CatalogRouteTests.cs`, `RateLimitTests.cs` and `ServiceEndpointTests.cs` onto it
- [X] T011 Create `backend/tests/Methy.Gateway.IntegrationTests/SignInStackFixture.cs`: start Keycloak with the committed realm file and Redis through Testcontainers, start the gateway against them, and give helpers that read and change accounts through Keycloak's admin API
- [X] T012 Create `backend/tests/Methy.Gateway.IntegrationTests/RealmTests.cs`: the realm imports, and read through the admin API, each sample account has exactly its roles from `data-model.md` and the lockout settings match `contracts/identity.md` (FR-006)

### HTTPS and one address

- [X] T013 [P] Write `backend/tests/Methy.Gateway.Tests/HttpsTests.cs`: plain HTTP gets 308 to HTTPS with no content, except `/health` and `/metrics` on the internal port; HSTS is sent for hosts other than `localhost` (R11)
- [X] T014 [P] Write `backend/tests/Methy.Gateway.Tests/AppHostingTests.cs`: unknown paths return `index.html`, unknown `/api` and `/auth` paths return 404 as Problem Details, and the page carries the Content Security Policy from R12
- [X] T015 Implement the redirect and HSTS in `backend/src/Methy.Gateway/Hosting/HttpsOnly.cs`, and use it in `backend/src/Methy.Gateway/Program.cs`. Give `appsettings.Development.json` endpoints named `Https` (`localhost:5001`) and `Http` (`localhost:5000`, redirect only), and match `launchSettings.json`, so that `dotnet run` still works
- [X] T016 Implement static files, the fallback to the app and the Content Security Policy (allowing form posts to Keycloak's address) in `backend/src/Methy.Gateway/Hosting/AppHosting.cs`, and use it in `Program.cs`
- [X] T017 [P] Turn off inlining of critical CSS for the production build and give the dev server `ssl` with the files in `infra/docker/certs/` in `frontend/methy-app/angular.json`
- [X] T018 [P] Point `frontend/methy-app/proxy.conf.json` at `https://localhost:5001` for `/api`, `/auth`, `/signin-oidc` and `/signout-callback-oidc`, keeping the host name
- [X] T019 Add a Node stage that builds the app from a `frontend` build context to `backend/src/Methy.Gateway/Dockerfile`, and copy its output into `wwwroot`. Add `frontend/methy-app/.dockerignore` for `node_modules`, `dist`, `.angular` and `coverage`, so that host files are not copied into the image
- [X] T020 Give `methy-gateway` in `infra/docker/docker-compose.yml` and `docker-compose.override.yml` the `frontend` build context, the certificate, listeners on 8080, 8081 and 8443, and ports 5001 and 5000 as in R11

### Remove the old token code (FR-011)

- [X] T021 Delete `frontend/methy-app/src/app/core/guards/` and `core/interceptors/`, and remove the interceptor from `app.config.ts`

### Keep the existing checks working over HTTPS (FR-019)

- [X] T022 [P] Create `e2e/Tests/LocalStack.cs` (gateway and dev server addresses, certificate errors ignored, sample password from the environment or `infra/docker/.env`), and use it in `e2e/Tests/BrowseRestaurantsTests.cs` and `AccessibilityTests.cs`. State in its summary that the stack must be started with a raised `RateLimit__PermitLimit`, because every test comes from one address
- [X] T023 [P] Use the gateway's internal HTTPS address and skip certificate checks in `load/gateway.js` and the `k6` service in `infra/docker/docker-compose.yml`
- [X] T024 [P] Start the gateway through Compose, after `scripts/setup-sign-in.ps1`, and scan it over HTTPS in `.github/workflows/zap.yml`
- [X] T025 [P] Add the `frontend` build context to `.github/workflows/docker.yml`
- [X] T026 Run `scripts/setup-sign-in.ps1` before the dev server starts, and wait for `https://localhost:4200`, in the accessibility job of `.github/workflows/build.yml`
- [X] T027 Check Keycloak's standard sign-in and registration pages, including a wrong password and a refused registration, with axe and by keyboard alone (open them with an authorisation request for the client) in `e2e/Tests/AccessibilityTests.cs`, and start SQL Server and Keycloak for it in `.github/workflows/build.yml` (FR-020). **If a rule fails, stop and ask the user** whether to allow a small override or record an exception (plan.md, Risks)

### Constitution (before any sign-in code)

- [X] T028 Replace the plain-HTTP exception in Principle V of `.specify/memory/constitution.md` with the wording under "Amendment" in [plan.md](./plan.md), as version 2.3.0 with today's date (FR-018). Do this once T015 to T020 work, and before any Story 1 code is merged

**Checkpoint**: `docker compose up` serves the app at `https://localhost:5001`, restaurant browsing works as before, and Keycloak shows its sign-in page over HTTPS

---

## Phase 3: User Story 1 - Sign in and out securely (Priority: P1) MVP

**Goal**: A user with an account signs in, sees their account page and signs out

**Independent Test**: Sign in as `customer@methy.local`, open the account page, reload it, sign out and check that the account page asks for sign-in again

**Limit until Story 4**: tokens are not renewed yet, so the account page stops working 5 minutes after sign-in

### Tests for User Story 1

- [X] T029 [P] [US1] Write `backend/tests/Methy.Shared.Tests/AuthenticationExtensionsTests.cs` with a test signing key: a good token is accepted; missing, forged, expired, wrong-issuer and wrong-audience tokens get 401 and are logged at `Warning` with path and trace id (`Access token claims.iss`, `Access token claims.aud`, `Access token claims.exp`)
- [X] T030 [P] [US1] Write `backend/tests/Methy.Services.Ordering.Tests/GetMyAccountTests.cs`: `GET /api/v1/me` returns name, email and roles as in `contracts/ordering-service.openapi.yml`, and 401 without a token
- [X] T031 [P] [US1] Write `backend/tests/Methy.Gateway.Tests/SessionStoreTests.cs`: the cookie carries only a key; `Session.key`, `Session.claims`, `Session.access token`, `Session.refresh token` and `Session.ID token` are stored server-side; the cookie has no expiry and matches `Cookies.__Host-methy-session`
- [X] T032 [P] [US1] Write `backend/tests/Methy.Gateway.Tests/ReturnUrlTests.cs`: only paths inside the app are kept; `//host`, `/\host`, absolute addresses encoded forms and values over 2000 characters become `/`
- [X] T033 [P] [US1] Write `backend/tests/Methy.Gateway.Tests/CsrfTests.cs`: `GET /api/v1/session` answers for both states and sets `Cookies.XSRF-TOKEN` and `Cookies.__Host-methy-csrf`; a state-changing request with a session and no valid token gets 403 and changes nothing
- [X] T034 [P] [US1] Write `backend/tests/Methy.Gateway.Tests/TokenForwardingTests.cs` with a fake upstream: the session's access token is added for `/api/v1/me`; an incoming `Authorization`, the cookies and the CSRF header never reach a service; no session gives 401, not a redirect
- [X] T035 [US1] Create `backend/tests/Methy.Gateway.IntegrationTests/KeycloakForms.cs`: helpers that follow the redirect to Keycloak and post its sign-in form
- [X] T036 [P] [US1] Write `backend/tests/Methy.Gateway.IntegrationTests/SignInFlowTests.cs`: sign in, read `/api/v1/session`, sign out, and confirm that the old cookie is useless and Keycloak asks for the password again; a wrong password and an unknown email give the same message
- [X] T037 [P] [US1] Write `backend/tests/Methy.Gateway.IntegrationTests/LockoutTests.cs`: after 5 wrong passwords the right one is refused with the same message (FR-006)
- [X] T038 [P] [US1] Write `backend/tests/Methy.Gateway.IntegrationTests/LogSafetyTests.cs`: capture the gateway's logs through sign-in, a protected request and sign-out, and find no password, token or session key in them (FR-021)

### Implementation for User Story 1

- [X] T039 [P] [US1] Implement `AddMethyAuthentication` in `backend/src/Methy.Shared/AuthenticationExtensions.cs` (R8, R9), reading `Access token claims.sub`, `Access token claims.name`, `Access token claims.email` and `Access token claims.roles`. Check `Access token claims.iss`, `Access token claims.aud` and `Access token claims.exp`, and log each refused request (401 and 403) at `Warning`, without the token (FR-021)
- [X] T040 [US1] Implement `GET /api/v1/me` in `backend/src/Methy.Services.Ordering/Accounts/GetMyAccount.cs`, wire authentication in `Program.cs`, and add the settings to `appsettings.json` and `appsettings.Development.json`
- [X] T041 [US1] Implement the session store over `IDistributedCache` with data protection keys in Redis in `backend/src/Methy.Gateway/Auth/SessionTicketStore.cs` (R2), storing `Session.key`, `Session.claims`, `Session.access token`, `Session.refresh token` and `Session.ID token`
- [X] T042 [US1] Configure the cookie and OpenID Connect handlers (PKCE, `prompt=login`, 401 and 403 instead of redirects for `/api`) in `backend/src/Methy.Gateway/Auth/SignInSetup.cs`, with settings bound in `Auth/SignInOptions.cs` (R1, R9). The session cookie follows `Cookies.__Host-methy-session`
- [X] T043 [P] [US1] Implement the return address rule in `backend/src/Methy.Gateway/Auth/ReturnUrl.cs`, including the 2000 character limit in `contracts/gateway.openapi.yml`
- [X] T044 [US1] Implement antiforgery and the check on state-changing requests in `backend/src/Methy.Gateway/Auth/CsrfProtection.cs` (R6), with `Cookies.__Host-methy-csrf` and `Cookies.XSRF-TOKEN`
- [X] T045 [US1] Implement `/auth/login`, `/auth/logout` and `/api/v1/session` as in `contracts/gateway.openapi.yml` in `backend/src/Methy.Gateway/Auth/SignInEndpoints.cs` (R5, R7)
- [X] T046 [US1] Attach the token and strip incoming credentials in `backend/src/Methy.Gateway/Auth/TokenForwarding.cs`, and add the protected `account` route and `ordering` cluster to `appsettings.json`
- [X] T047 [US1] Wire sign-in into `backend/src/Methy.Gateway/Program.cs` with the request limit on the new endpoints, add settings to `appsettings.json` and `appsettings.Development.json`, and pass them, the client secret and the Redis password in `infra/docker/docker-compose.yml`
- [X] T048 [US1] Log and count sign-ins and sign-outs, with no token, password or session key, in `backend/src/Methy.Gateway/Auth/SignInEvents.cs` (R14)
- [X] T049 [P] [US1] Create `session.service.ts`, `session.models.ts` and `browser-location.ts` (full-page navigation, replaceable in tests) with specs in `frontend/methy-app/src/app/core/auth/`: load the session without delaying the first page, and sign out by form post (`contracts/app-pages.md`)
- [X] T050 [US1] Create the header with "Sign in", the user's name and "Sign out", with its spec, in `frontend/methy-app/src/app/shared/header/`, and add it to `app.html`, `app.ts` and `app.spec.ts`
- [X] T051 [US1] Create the signed-in guard with its spec in `frontend/methy-app/src/app/core/auth/auth.guard.ts`, and protect `/profile` in `app.routes.ts` and `app.routes.spec.ts`. In `e2e/Tests/AccessibilityTests.cs`, fake `/api/v1/session` separately from other `/api` calls, signed in for `/profile`
- [X] T052 [US1] Build the account page with loading and error states, and its spec, in `frontend/methy-app/src/app/features/profile/profile.page.ts`. Fake `/api/v1/me` for the account page in `e2e/Tests/AccessibilityTests.cs`
- [X] T053 [US1] Write `e2e/Tests/SignInTests.cs` (the acceptance scenarios of Story 1, including the `http://` address and keyboard use, and a check that local storage, session storage and script-readable cookies hold no token, SC-004), and add the account page and header, signed in and out, to `e2e/Tests/AccessibilityTests.cs`

**Checkpoint**: Story 1 works on its own

---

## Phase 4: User Story 2 - Create a customer account (Priority: P2)

**Goal**: A visitor registers and is signed in as a customer

**Independent Test**: Register a new email address and check that the account page shows the role `customer` only

### Tests for User Story 2

- [X] T054 [US2] Write `backend/tests/Methy.Gateway.IntegrationTests/RegistrationTests.cs`: registration signs in with `customer` only; a second registration with the same email creates nothing; a short password and one equal to the email are refused with the failed rule (`Account.password`, `Account.email`, `Account.roles`). Add a registration form helper to `KeycloakForms.cs`
- [X] T055 [US2] Write `backend/tests/Methy.Gateway.Tests/SignInEndpointTests.cs`: `/auth/register` asks Keycloak for the registration page and keeps a safe return address

### Implementation for User Story 2

- [X] T056 [US2] Add `/auth/register` with `prompt=create` to `backend/src/Methy.Gateway/Auth/SignInEndpoints.cs` and `SignInSetup.cs`
- [X] T057 [US2] Add "Create account" to the header and its spec in `frontend/methy-app/src/app/shared/header/`
- [X] T058 [US2] Write `e2e/Tests/RegistrationTests.cs` for the acceptance scenarios of Story 2

**Checkpoint**: Stories 1 and 2 work

---

## Phase 5: User Story 3 - Only the right people get in (Priority: P3)

**Goal**: Each protected page and request is open only to the right users

**Independent Test**: With each sample account and signed out, try every protected page and request, and compare with the table in FR-012

### Tests for User Story 3

- [X] T059 [P] [US3] Extend `frontend/methy-app/src/app/core/auth/auth.guard.spec.ts` with every role, several roles and signed out against every route in `contracts/app-pages.md`
- [X] T060 [P] [US3] Write `e2e/Tests/AccessTests.cs`: the same matrix in the browser; `/api/v1/me` directly without a session and with a forged cookie or token; and a form posted from another origin to `/auth/logout` changes nothing (SC-003)

### Implementation for User Story 3

- [X] T061 [US3] Add the role guard to `frontend/methy-app/src/app/core/auth/auth.guard.ts`, and apply it to `/orders`, `/delivery` and `/admin` in `app.routes.ts` and `app.routes.spec.ts` (`Account.roles`). In `e2e/Tests/AccessibilityTests.cs`, give `/orders`, `/delivery` and `/admin` a faked session with the matching role
- [X] T062 [P] [US3] Create the no-access page with its spec in `frontend/methy-app/src/app/shared/no-access/`
- [X] T063 [US3] Add the `/no-access` route to `frontend/methy-app/src/app/app.routes.ts`, keeping the requested address in the address bar
- [X] T064 [US3] Show only the links the user's roles allow in `frontend/methy-app/src/app/shared/header/`, with spec cases
- [X] T065 [US3] Log and count refused requests (401 and 403) with user id and trace id in `backend/src/Methy.Gateway/Auth/SignInEvents.cs`, with a case in `backend/tests/Methy.Gateway.Tests/CsrfTests.cs`
- [X] T066 [US3] Add the no-access page to `e2e/Tests/AccessibilityTests.cs`

**Checkpoint**: Stories 1 to 3 work

---

## Phase 6: User Story 4 - Stay signed in, and know when you are not (Priority: P4)

**Goal**: Active users are not interrupted, and ended sessions are clear to the user

**Independent Test**: With short time limits, check renewal while active, expiry while idle, and what happens when the account is disabled

### Tests for User Story 4

- [X] T067 [P] [US4] Write `backend/tests/Methy.Gateway.Tests/SessionLifetimeTests.cs` with `FakeTimeProvider`, also driving the in-memory cache: `Session.expiry` slides with use and ends after the idle limit; `Session.signed_in_at` ends the session after the lifetime however active
- [X] T068 [P] [US4] Write `backend/tests/Methy.Gateway.Tests/TokenRenewalTests.cs` with a fake token endpoint: renewal under 30 seconds left updates tokens and claims; a refusal ends the session; an unreachable Keycloak keeps it and gives 503 on protected requests only
- [X] T069 [P] [US4] Write `backend/tests/Methy.Gateway.Tests/SessionUnavailableTests.cs` with a failing cache: `/api/v1/session` and protected requests give 503, restaurant requests still answer, and the cookie is not removed; an expired sign-in attempt starts sign-in again once, and a second failure shows the problem page
- [X] T070 [P] [US4] Write `backend/tests/Methy.Gateway.IntegrationTests/SessionTests.cs`: two gateway copies share a session and it survives a restart (FR-009); disabling the account, removing a role and ending its sessions take effect at the next renewal (`Account.enabled`, `Account.roles`)

### Implementation for User Story 4

- [X] T071 [US4] Enforce the idle and absolute limits, both configurable, in `backend/src/Methy.Gateway/Auth/SessionLifetime.cs` and `SessionTicketStore.cs` (R3), using `Session.signed_in_at` and `Session.expiry`
- [X] T072 [US4] Implement token renewal in `backend/src/Methy.Gateway/Auth/TokenRenewal.cs`, and call it with the lifetime check from the cookie events in `SignInSetup.cs` (R4)
- [X] T073 [US4] Answer 503 when sessions or Keycloak cannot be reached, with short Redis timeouts, restart an expired sign-in attempt once, and send other failures to `/sign-in-problem`, in `backend/src/Methy.Gateway/Auth/SignInUnavailable.cs`, `SessionTicketStore.cs` and `SignInSetup.cs`
- [X] T074 [US4] Log and count ended sessions and failed renewals in `backend/src/Methy.Gateway/Auth/SignInEvents.cs`
- [X] T075 [US4] Create the 401 handling interceptor with its spec in `frontend/methy-app/src/app/core/auth/unauthorized.interceptor.ts`, and register it in `app.config.ts`
- [X] T076 [P] [US4] Create the sign-in problem page with its spec in `frontend/methy-app/src/app/shared/sign-in-problem/`
- [X] T077 [US4] Add the `/sign-in-problem` route to `app.routes.ts`, and the "Sign-in unavailable" state to `shared/header/` and `core/auth/session.service.ts` in `frontend/methy-app/src/app/`, with spec cases
- [X] T078 [US4] Write `e2e/Tests/SessionTests.cs`: ended session returns to the same page; a sign-out in one tab is noticed in another; add the sign-in problem page and unavailable header to `e2e/Tests/AccessibilityTests.cs`

**Checkpoint**: All four stories work

---

## Phase 7: Polish and Cross-Cutting Concerns

- [X] T079 [P] Update `README.md`: the setup script, the reset for existing databases, new addresses and ports, sample accounts, the certificate step and Keycloak logs
- [X] T080 [P] Update `CONTRIBUTING.md`, `api/README.md`, `load/README.md` and `docs/architecture/folder-structure.md` for sign-in, the new test project and HTTPS
- [X] T081 [P] Update the gateway address and requests in `postman/methy-gateway.postman_collection.json` and `postman/methy-local.postman_environment.json`
- [X] T082 [P] Rewrite `frontend/methy-app/src/app/features/profile/README.md` to describe the account page as built
- [X] T083 [P] Mark build step 2 as built in `docs/architecture/target-architecture.md` and `docs/architecture/flows/README.md`
- [X] T084 Run `.github/workflows/zap.yml`'s commands locally and fix or justify every warning
- [ ] T085 Run the load test and the full backend, frontend and end-to-end suites, and check coverage is at least 70% (`backend/coverage.runsettings`)
- [ ] T086 From a fresh clone, follow `specs/003-sign-in/quickstart.md` from start to end, including the by-hand table, and check SC-008. For SC-006, load `/profile` 20 times with the browser's network panel open: at least 19 must show content within 1 second
- [ ] T087 Draft a note for [issue #86](https://github.com/sagar-pandit/methy-app/issues/86) listing the settings the Kubernetes files now lack, in `specs/003-sign-in/kubernetes-note.md`, and ask the user before posting it

---

## Dependencies and Execution Order

```mermaid
flowchart LR
  S[Phase 1: Setup] --> F[Phase 2: Foundational]
  F --> US1[US1: Sign in and out]
  US1 --> US2[US2: Registration]
  US1 --> US3[US3: Access]
  US1 --> US4[US4: Staying signed in]
  US2 & US3 & US4 --> P[Phase 7: Polish]
```

- **Foundational** blocks every story. Within it: T007 and T008 before T009; T009 and T010 before T011 and T012; T010 before T013 and T014; T013 and T014 before T015 and T016; T017 to T020 before T022 to T027; T015 to T020 and T027 before T028, which comes before any Story 1 task.
- **US1** blocks the others, because they all need a session.
- **US2, US3 and US4** do not depend on each other. They share `SignInSetup.cs`, `SignInEvents.cs`, `app.routes.ts` and the header, so do them one at a time unless those edits are merged carefully.
- In Story 1, T035 before T036, T037 and T038.
- Within a story: tests first, then the service side, then the app, then end-to-end.

## Parallel Examples

```text
US1 tests:           T029, T030, T031, T032, T033, T034
                     then, after T035: T036, T037, T038
US1 early code:      T039, T043, T049
US3 tests:           T059, T060
US4 tests:           T067, T068, T069, T070
Foundational checks: T022, T023, T024, T025
Documentation:       T079, T080, T081, T082, T083
```

US2 has no tasks that can run in parallel.

## Implementation Strategy

1. **Setup and Foundational** (T001 to T028): HTTPS and Keycloak are in place and nothing that worked before is broken. This is worth a pull request of its own.
2. **MVP** (T029 to T053): sign in and out. Validate it with the Story 1 independent test. It is a demonstration point, not a finished product, because tokens are not renewed until Story 4.
3. **Then one story at a time**: US2, US3, US4, each tested at its checkpoint.
4. **Polish** (T079 to T087).

## Notes

- Commit after each task or small group, with a conventional commit message.
- Keep methods under about 20 lines and classes under 200, as the constitution asks.
- Keycloak imports the realm only once. After changing `methy-realm.json`, run `scripts/reset.ps1`.
