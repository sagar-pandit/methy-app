# Methi — Food Delivery Platform

A microservices-based food delivery platform built with .NET 10, Angular 22, and Docker.

---

## Target Design

The approved architecture is in
[docs/architecture/target-architecture.md](docs/architecture/target-architecture.md): a YARP
gateway, Catalog, Ordering, Payment, Delivery and Notification services, Keycloak, Redis and
RabbitMQ. Its first two build steps, browsing restaurants and signing in, are built, and so is the first
part of the third: placing and paying for an order. The rest of this file describes the code as it is
today.

---

## Overview

Methi is a full-stack food delivery application. Today a visitor can browse a paged list of restaurants,
see which are open, and read their menus, without signing in. People can create a customer account, sign
in and out, and see their account. A customer can fill a basket, check out, pay with a test payment
method and follow their orders (see [Ordering](#ordering)). Administrators can manage
restaurants, menus, opening hours, cities and staff with requests, and restaurant staff their own menu and
hours; the areas for deliveries and administration have no screens yet. The code consists of:

- **6 ASP.NET Core microservices** — Gateway, Catalog, Ordering, Payment, Notification, Delivery
- **Angular 22 SPA** — standalone components, Material 3 design system, SCSS, ESLint
- **Keycloak** — accounts, sign-in, registration and roles
- **Redis** — the signed-in sessions. Browsers hold only a session cookie; the gateway keeps the tokens
- **SQL Server 2022** — Catalog, Ordering and Payment each have their own database and login
  (`methi_catalog`, `methi_ordering`, `methi_payment`), and Keycloak has `methi_keycloak`
- **RabbitMQ** — the only way services talk to each other, with an outbox, an inbox and dead letters
- **Docker Compose V2** — single-command local environment with health checks on every service
- **Observability** — structured logs, traces and metrics in every service, with optional Prometheus, Grafana, Jaeger and Loki
- **GitHub Actions** — checks every pull request (see [Checks](#checks))
- **SonarQube Cloud** — code quality, duplication and coverage of new code

---

## Prerequisites

| Tool           | Minimum Version | Install                                                           |
| -------------- | --------------- | ----------------------------------------------------------------- |
| .NET SDK       | 10.0.405        | [dot.net](https://dotnet.microsoft.com/download)                  |
| Node.js        | 26.x LTS        | [nodejs.org](https://nodejs.org/)                                 |
| Angular CLI    | 22.x            | `npm install -g @angular/cli@22`                                  |
| Docker Desktop | 4.x             | [docker.com](https://www.docker.com/products/docker-desktop)      |
| PowerShell     | 7.x             | [github.com/PowerShell](https://github.com/PowerShell/PowerShell) |

---

## Quick Start

Run every command from the repository root, in PowerShell.

### 1. Clone and configure

```powershell
git clone https://github.com/sagar-pandit/methi-app.git
cd methi-app
Copy-Item .env.example infra/docker/.env    # Skip this if you already have the file
# Edit infra/docker/.env and set SA_PASSWORD, the database passwords and the RabbitMQ credentials.
# Leave the sign-in secrets empty: the next step fills them in.
```

### 2. Set up

```powershell
./scripts/setup.ps1
```

This installs the dependencies and then runs `./scripts/setup-sign-in.ps1`, which:

- trusts the .NET development certificate, so Windows may ask you to confirm
- copies that certificate into `infra/docker/certs/`, for the gateway, Keycloak and the frontend
- writes random sign-in secrets into `infra/docker/.env`

Both the certificate and `.env` stay on your machine; Git ignores them. To run only this part, for
example after the certificate expires, run `./scripts/setup-sign-in.ps1`. It never changes a secret that
is already set.

**If you ran the stack before sign-in was added**, recreate the databases once. This deletes all local
data:

```powershell
./scripts/reset.ps1
```

### 3. Start all services

```powershell
docker compose --project-directory infra/docker up --build
```

Then open `https://localhost:5001`. This also creates the databases, runs the migrations, loads 50
sample restaurants, sends their menus to Ordering, sets up RabbitMQ and imports the Keycloak realm. The
first start takes a few minutes.

To check a service, open its `/health` page, for example `https://localhost:5001/health`.
`http://localhost:5002/health/ready` also checks that Catalog can reach its database.

To load the sample data again later, run `./scripts/seed-db.ps1`. It only adds what is missing.

The gateway allows each network address 120 requests a minute. To change this, set `RateLimit__PermitLimit`
in the shell before you start the services.

To start Prometheus, Grafana, Jaeger and Loki as well:

```powershell
docker compose --project-directory infra/docker --profile observability up --build
```

### 4. Start the frontend (only to work on it)

The gateway already serves the app. To see frontend changes as you make them, run the dev server in a
second terminal:

```powershell
npm --prefix frontend/methi-app start
# Open https://localhost:4200
```

### Stop or reset

```powershell
# Stop everything, including the monitoring tools; the database is kept
docker compose --project-directory infra/docker --profile observability down

# Delete all local data and start again empty
./scripts/reset.ps1
```

---

## Signing In

The sample accounts all use the password in `SAMPLE_USER_PASSWORD` in `infra/docker/.env`.

| Email                  | Roles            |
| ---------------------- | ---------------- |
| `customer@methi.local` | customer         |
| `staff@methi.local`    | restaurant-staff |
| `driver@methi.local`   | driver           |
| `admin@methi.local`    | admin            |
| `multi@methi.local`    | customer, driver |

"Create account" makes a `customer`. Other roles are given in the Keycloak console,
`https://localhost:8443/admin`: user `admin`, password `KEYCLOAK_ADMIN_PASSWORD`. The `admin` role inside
Methi does not give access to that console.

A session ends after 30 minutes without use, after 10 hours, or when the browser closes. Five wrong
passwords lock an account for one minute.

Keycloak writes failed sign-ins and registrations to its log:

```powershell
docker compose --project-directory infra/docker logs keycloak
```

The console also keeps every sign-in and administrator action, under **Events** in the `methi` realm.
Keycloak reads the realm file, `infra/docker/keycloak/methi-realm.json`, only when the realm does not
exist yet. After changing it, run `./scripts/reset.ps1`.

---

## Ordering

Sign in as `customer@methi.local`, add dishes from an open restaurant, and check out. Payment is
pretended: choose what the test payment method does.

| Test method            | What happens                                                         |
| ---------------------- | -------------------------------------------------------------------- |
| Approves               | The order waits for the restaurant within seconds                    |
| Declines               | The order is cancelled and the items go back into the basket         |
| Answers late           | The answer comes on the second try, about a minute later             |
| Never answers          | The order is cancelled after 5 minutes                               |
| Cannot be charged      | Accepted, then cancelled and the items go back into the basket       |
| Charged, answers late  | Accepted; preparation starts after about a minute                    |
| Charging never answers | Accepted, stays "taking payment"; an error is logged after 5 minutes |

An order that the restaurant does not answer is cancelled after 8 minutes and the held money is
released.

Restaurant staff answer orders with requests; there is no staff screen yet. The sample user
`staff@methi.local` is linked to the Spice Garden in Pune. They list the waiting orders
(`GET /api/v1/staff/orders`), accept or reject one, and mark an accepted one ready. The money is taken
when the order is accepted, and only then. An administrator adds and removes staff under
`/api/v1/admin/restaurants/{restaurantId}/staff`, using the person's account id from Keycloak; the
`restaurant-staff` role is given in Keycloak. See
[the quickstart](specs/006-restaurant-orders/quickstart.md).

Every restaurant belongs to a city, and delivery is only within it. As `admin@methi.local`, add a
restaurant with `POST /api/v1/admin/restaurants`. It starts inactive: set its opening hours, add a menu
section and a dish, then activate it, and customers can order from it. Staff change the menu and hours of
their own restaurant under `/api/v1/staff/restaurant`. Every change applies while the system runs; see
[the gateway contract](api/gateway.openapi.yml) and
[the quickstart](specs/007-restaurant-menu-management/quickstart.md). A message that keeps failing is set aside.
After fixing the cause, send a service's set-aside messages again with:

```powershell
docker compose --project-directory infra/docker run --rm methi-ordering --replay-dead-letters
```

---

## Checks

```powershell
dotnet test backend/Methi.slnx                                      # Backend tests; needs Docker running
npm --prefix frontend/methi-app test -- --watch=false --coverage    # Frontend tests with coverage
npm run format:check                                                # Formatting; fix with: npm run format
```

The integration tests start containers of their own (SQL Server, RabbitMQ, Keycloak and Redis) and
remove them afterwards. The end-to-end tests are described in [CONTRIBUTING.md](CONTRIBUTING.md#code-quality-gates).

CI runs these on every pull request, along with the builds, linting and all six Docker images. It fails
if line coverage is below 70% for the backend or the frontend. The full list is in
[CONTRIBUTING.md](CONTRIBUTING.md#code-quality-gates).

---

## Service Ports

| Service              | Host Port | Path                     |
| -------------------- | --------- | ------------------------ |
| API Gateway          | 5001      | `https://localhost:5001` |
| Redirect to HTTPS    | 5000      | `http://localhost:5000`  |
| Keycloak             | 8443      | `https://localhost:8443` |
| Catalog Service      | 5002      | `http://localhost:5002`  |
| Ordering Service     | 5003      | `http://localhost:5003`  |
| Payment Service      | 5004      | `http://localhost:5004`  |
| Notification Service | 5005      | `http://localhost:5005`  |
| Delivery Service     | 5006      | `http://localhost:5006`  |
| Angular dev server   | 4200      | `https://localhost:4200` |
| SQL Server           | 1433      | —                        |
| RabbitMQ AMQP        | 5672      | —                        |
| RabbitMQ Management  | 15672     | `http://localhost:15672` |
| Prometheus \*        | 9090      | `http://localhost:9090`  |
| Grafana \*           | 3000      | `http://localhost:3000`  |
| Jaeger UI \*         | 16686     | `http://localhost:16686` |

\* Only with the `observability` profile.

Ports are open to this machine only. Redis has no port outside the Docker network. Set `SQL_HOST_PORT` in
`infra/docker/.env` if another SQL Server already uses 1433.

Loki keeps the logs of all services and has no page of its own. To search them, open Grafana, go to
**Explore** and choose **Loki**. For example, `{service_name="Methi.Gateway"}` shows the gateway's logs.

To find the logs of a failed request, take the `traceId` from the error response. The part between its first
and second hyphen is the trace id: search for `{service_name=~"Methi.+"} | trace_id="<trace id>"`.

---

## Folder Structure

```text
methi/
├── backend/                  # .NET solution — 6 services + 2 shared libs + 13 test projects
│   ├── src/
│   │   ├── Methi.Gateway/
│   │   ├── Methi.Services.Catalog/
│   │   ├── Methi.Services.Ordering/
│   │   ├── Methi.Services.Payment/
│   │   ├── Methi.Services.Notification/
│   │   ├── Methi.Services.Delivery/
│   │   ├── Methi.Messaging/   # Messages, outbox, inbox and dead letters
│   │   └── Methi.Shared/      # Shared service setup: logging, tracing, metrics, health, API docs
│   └── tests/                 # XUnit unit tests, and integration tests that use containers
├── frontend/
│   └── methi-app/             # Angular 22 SPA (standalone, Material 3)
│       └── src/app/
│           ├── core/           # Session, route guards and the 401 interceptor
│           ├── shared/         # Standalone shared components, directives, pipes
│           └── features/       # Feature modules: restaurants, basket, checkout, orders, ...
├── e2e/                       # Playwright .NET end-to-end tests (standalone project)
├── infra/
│   ├── docker/                # Docker Compose V2 + override + Keycloak realm, RabbitMQ and SQL init
│   ├── k8s/                   # Kubernetes manifests (namespace, deployments, services, ingress)
│   └── observability/         # Prometheus, Grafana, Jaeger configs
├── api/                       # OpenAPI files (one per service) and the AsyncAPI file
├── docs/                      # Architecture docs, ADRs
├── postman/                   # API collections and local environment
├── scripts/                   # setup.ps1, setup-sign-in.ps1, seed-db.ps1, reset.ps1
├── specs/                     # Speckit feature specs, plans, and tasks
├── .github/                   # GitHub Actions workflows, PR template, Dependabot
├── .husky/                    # Git hooks (pre-commit, commit-msg)
└── README.md
```

---

## Troubleshooting

### SQL Server won't start

Ensure Docker Desktop has at least 2 GB RAM allocated. The SA_PASSWORD must meet SQL Server complexity requirements (uppercase, lowercase, digit, special char, 8+ chars).

SQL Server data is kept in a Docker volume, so a new SA_PASSWORD only applies to a new volume. Run `./scripts/reset.ps1` to start again with an empty database.

### The browser warns about the certificate

Run `./scripts/setup-sign-in.ps1`, then close and reopen the browser. Restart the containers if it wrote a
new certificate.

### Signing in shows the sign-in problem page

Keycloak or the session store is not running or not ready. Check `docker compose --project-directory
infra/docker ps` and the Keycloak log. Browsing restaurants keeps working meanwhile.

### `dotnet build` fails with version errors

Run `dotnet --version` and verify it shows `10.0.x`. Check `global.json` at the repo root.

### Running Catalog outside Docker

Catalog keeps no connection string in its settings files. Give it one once, with the password from
`infra/docker/.env`:

```powershell
dotnet user-secrets --project backend/src/Methi.Services.Catalog set ConnectionStrings:Default "Server=localhost,1433;Database=methi_catalog;User Id=methi_catalog;Password=<CATALOG_DB_PASSWORD>;TrustServerCertificate=true"
```

### Port conflicts

Stop other services using the ports listed above. Another SQL Server on port 1433 is a common cause; set
`SQL_HOST_PORT` in `infra/docker/.env` to another port. The ports 5001, 8443 and 4200 are also written
into the Keycloak realm and the sign-in settings, so keep them.

### Containers from the old service names are still running

The User, Restaurant and Order services were removed or renamed. Clear their containers with `docker compose --project-directory infra/docker up --remove-orphans`.

---

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) for branch naming, commit message conventions, and PR workflow.

---

## License

MIT — see [LICENSE](LICENSE).
