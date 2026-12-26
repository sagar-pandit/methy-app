# Research: Sign In

Each entry gives the decision, the reason and what else was considered. Keycloak behaviour was checked against its documentation and source for 26.8 on 2026-12-25.

## R1. Gateway sign-in

- **Decision**: ASP.NET Core cookie and OpenID Connect handlers in the gateway: authorization code with PKCE, a confidential client, and `prompt=login` on every sign-in.
- **Reason**: ADR-002 and flow 01. `prompt=login` means an ended Methi session is never restored silently by a Keycloak session that is still alive.
- **Alternatives**: Duende.BFF (needs a commercial licence). oauth2-proxy (hides what this feature is meant to teach). Tokens in Angular (rejected in ADR-002).

## R2. Session storage

- **Decision**: An `ITicketStore` over `IDistributedCache`, backed by its own Redis. The cookie holds only a random session key. Cookie encryption keys are also kept in Redis.
- **Reason**: Tokens never reach the browser, and sessions survive gateway restarts and work across copies (FR-009, FR-011). `IDistributedCache` can be replaced by an in-memory one in unit tests.
- **Alternatives**: Tokens inside an encrypted cookie (large, and a sign-out cannot take it back). Sticky sessions (lost on restart).
- **Accepted**: Redis holds tokens and keys unencrypted. It has a password and no published port.

## R3. Time limits

- **Decision**: The gateway enforces both. Idle: the Redis entry has a 30-minute sliding expiry. Absolute: the ticket records when the user signed in, and is refused 10 hours later. Keycloak's own limits are set to 36 minutes idle and 10 hours.
- **Reason**: Keycloak counts idle time from the last token renewal, not the last request. Renewal happens at most 5 minutes before the last request, so 36 minutes never ends a session early.
- **Alternatives**: The cookie handler's sliding expiration (renews only past half-life, so the real limit varies between 15 and 30 minutes, and it would push the 10-hour limit back).
- **Browser close** (FR-008a): the cookie has no expiry date, and Keycloak's "Remember me" stays off.

## R4. Renewing tokens

- **Decision**: Write the renewal in the cookie handler's `OnValidatePrincipal`. When the 5-minute access token has less than 30 seconds left, exchange the refresh token, rebuild the user's claims and save the session. If Keycloak refuses, end the session. If Keycloak cannot be reached, keep the session and answer 503 on protected requests.
- **Reason**: About 50 lines that teach refresh tokens. A disabled account, a removed role or an admin ending sessions takes effect within 5 minutes (FR-007a).
- **Alternatives**: Duende.AccessTokenManagement (does the same, and teaches less).
- **Accepted**: two requests at the same moment may both renew. Keycloak allows that by default, and the later save wins.

## R5. Sign out

- **Decision**: A form `POST /auth/logout` carrying the CSRF token. The gateway deletes the session and uses the standard OpenID Connect sign-out redirect to Keycloak, which ends Keycloak's session for that browser.
- **Reason**: Built into the handler. The ID token in the redirect is never readable by page scripts, and services do not accept it (wrong audience).
- **Alternatives**: Calling Keycloak's logout endpoint from the gateway with the refresh token (Keycloak calls this a legacy format and advises against it).

## R6. Forged requests

- **Decision**: ASP.NET Core antiforgery. `GET /api/v1/session` sets a readable `XSRF-TOKEN` cookie, and Angular's `HttpClient` returns it in `X-XSRF-TOKEN`. The gateway checks every state-changing request that has a session. The session cookie is `SameSite=Lax`.
- **Reason**: Flow 01 asks for a CSRF token. `SameSite` alone is not enough, because every port on `localhost` counts as the same site.
- **Alternatives**: A fixed custom header (weaker). `SameSite` only.

## R7. Where account details come from

- **Decision**: Two endpoints. The gateway's `GET /api/v1/session` tells the app who is signed in. Ordering's `GET /api/v1/me` returns the caller's own details after validating the token itself.
- **Reason**: FR-013 needs a protected request handled by a service. Ordering will own customers' contact details. The header must not depend on Ordering being up.
- **Alternatives**: Only the gateway endpoint (proves nothing about services). A new User service (rejected in the design).

## R8. Token validation in services

- **Decision**: `JwtBearer` set up once in `Methi.Shared`: check signature, issuer, audience `methi-api` and expiry, with 30 seconds of clock skew. Keycloak mappers add the audience and a flat `roles` claim.
- **Reason**: The default 5 minutes of skew would double the time a removed role keeps working. Flat claims need no parsing code.

## R9. One Keycloak, two addresses

- **Decision**: `KC_HOSTNAME=https://localhost:8443` with `KC_HOSTNAME_BACKCHANNEL_DYNAMIC=true`. The gateway and services fetch metadata and keys from `http://keycloak:8080`, and expect the issuer `https://localhost:8443/realms/methi`.
- **Reason**: The browser needs HTTPS on this machine, and containers cannot use `localhost` to reach Keycloak. Internal traffic may be plain (FR-016).
- **Alternatives**: Proxying Keycloak through the gateway (puts its pages on the app's origin, and differs from the design diagram). A hosts file entry (extra setup step).

## R10. Certificate

- **Decision**: The .NET development certificate, trusted once and exported as PEM by `scripts/setup-sign-in.ps1`. The gateway, Keycloak and the Angular dev server use the same files. The script also generates missing secrets into `infra/docker/.env`.
- **Reason**: No extra tool, and one step (SC-008). It covers `localhost`.
- **Alternatives**: mkcert (another install). Self-signed with OpenSSL (manual trust on each system).

## R11. Ports and plain HTTP

| Port on this machine | Goes to                            | Use                       |
| -------------------- | ---------------------------------- | ------------------------- |
| 5001                 | gateway 8443, HTTPS                | The app and its API       |
| 5000                 | gateway 8081, HTTP                 | Redirects to 5001 only    |
| 8443                 | Keycloak 8443, HTTPS               | Sign-in pages and console |
| not published        | gateway 8080, HTTP                 | `/health` and `/metrics`  |

- Every published port, including the existing ones, is bound to `127.0.0.1` (FR-016).
- HSTS is sent, except for `localhost`, so that it does not force HTTPS on other local tools such as Grafana.
- Load tests and ZAP use the gateway's HTTPS port inside the network.

## R12. Gateway serves the app

- **Decision**: A Node stage in the gateway's Dockerfile builds Angular, using a second build context named `frontend`. Unknown paths return `index.html`, but unknown `/api` and `/auth` paths return 404. The app is sent with a Content Security Policy, and Angular's inlining of critical CSS is turned off because it needs an inline script.
- **Reason**: One origin (FR-017). The policy limits what an injected script could do.
- **Local development**: `ng serve` runs on `https://localhost:4200` and proxies `/api`, `/auth` and the OpenID Connect callbacks to the gateway, keeping the host name, so sign-in works there too.

## R13. Keycloak settings

- **Database**: SQL Server, database `methi_keycloak`, its own login, `READ_COMMITTED_SNAPSHOT ON`.
- **Realm**: imported from a committed file at startup. Secrets are `${VARIABLE}` placeholders filled from the environment. An existing realm is left unchanged, so a change to the file needs a reset.
- **Lockout**: temporary, 5 failures, "multiples" strategy, 60-second step, 900-second maximum. The quick-login check is set to 0, because by default two fast attempts lock the account. A locked user sees the usual "Invalid username or password".
- **Registration**: opened by the app with `prompt=create`.
- **Health**: on management port 9000 over plain HTTP, inside the network only.

## R14. Failed sign-ins and logs

- **Decision**: Keycloak's realm events are saved and written to its log. The gateway logs sign-in, sign-out, ended sessions and refusals with the user id and trace id, and counts them in Prometheus.
- **Reason**: Passwords are typed into Keycloak, so only Keycloak sees failures (FR-021).
- **Accepted**: Keycloak's logs are read with `docker compose logs`, not in Loki.

## R15. Testing

- **Unit**: gateway with an in-memory cache, temporary encryption keys and a fake token endpoint. Services with a test signing key.
- **Integration**: real Keycloak (with its built-in database) and Redis through Testcontainers, using the committed realm file. Covers the full sign-in, token claims, password rules, lockout and two gateway copies sharing a session.
- **End-to-end**: Playwright against the gateway over HTTPS.
- **Accessibility**: app pages with faked answers, as now. Keycloak's pages need Keycloak, so that CI job starts it with its database.
