# Methy — Food Delivery Platform

A microservices-based food delivery platform built with .NET 10, Angular 22, and Docker.

---

## Target Design

The approved architecture is in
[docs/architecture/target-architecture.md](docs/architecture/target-architecture.md): a YARP
gateway, Catalog, Ordering, Payment, Delivery and Notification services, Keycloak, Redis and
RabbitMQ. **It is not built yet.** The rest of this file describes the code as it is today.

---

## Overview

Methy is a full-stack food delivery application. Today a visitor can browse a paged list of restaurants,
see which are open, and read their menus, without signing in. The code consists of:

- **6 ASP.NET Core microservices** — Gateway, Catalog, Ordering, Payment, Notification, Delivery
- **Angular 22 SPA** — standalone components, Material 3 design system, SCSS, ESLint
- **SQL Server 2022** — Catalog has its own `methy_catalog` database and a login that can only read it;
  the other services still share `methy` (one database per service in the target design)
- **RabbitMQ** — starts with its exchange and queue set up; no service publishes or consumes yet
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

### 1. Clone and set up

```powershell
git clone https://github.com/sagar-pandit/methy-app.git
cd methy-app
./scripts/setup.ps1
```

### 2. Configure environment variables

```powershell
Copy-Item .env.example infra/docker/.env
# Edit infra/docker/.env and set SA_PASSWORD, CATALOG_DB_PASSWORD and the RabbitMQ credentials
```

### 3. Start all services

```powershell
docker compose --project-directory infra/docker up --build
```

This also creates the databases, runs the Catalog migrations, loads 50 sample restaurants and imports the
RabbitMQ definitions. To check a service, open its `/health` page, for example `http://localhost:5000/health`.
`http://localhost:5002/health/ready` also checks that Catalog can reach its database.

To load the sample data again later, run `./scripts/seed-db.ps1`. It only adds what is missing.

The gateway allows each network address 120 requests a minute. To change this, set `RateLimit__PermitLimit`
in the shell before you start the services.

To start Prometheus, Grafana, Jaeger and Loki as well:

```powershell
docker compose --project-directory infra/docker --profile observability up --build
```

### 4. Start the frontend

In a second terminal:

```powershell
npm --prefix frontend/methy-app start
# Open http://localhost:4200
```

### Stop or reset

```powershell
# Stop everything, including the monitoring tools; the database is kept
docker compose --project-directory infra/docker --profile observability down

# Delete all local data and start again empty
./scripts/reset.ps1
```

---

## Checks

```powershell
dotnet test backend/Methy.slnx                                      # Backend tests; needs Docker running
npm --prefix frontend/methy-app test -- --watch=false --coverage    # Frontend tests with coverage
npm run format:check                                                # Formatting; fix with: npm run format
```

The Catalog integration tests start a SQL Server container of their own and remove it afterwards.

CI runs these on every pull request, along with the builds, linting and all six Docker images. It fails
if line coverage is below 70% for the backend or the frontend. The full list is in
[CONTRIBUTING.md](CONTRIBUTING.md#code-quality-gates).

---

## Service Ports

| Service              | Host Port | Path                     |
| -------------------- | --------- | ------------------------ |
| API Gateway          | 5000      | `http://localhost:5000`  |
| Catalog Service      | 5002      | `http://localhost:5002`  |
| Ordering Service     | 5003      | `http://localhost:5003`  |
| Payment Service      | 5004      | `http://localhost:5004`  |
| Notification Service | 5005      | `http://localhost:5005`  |
| Delivery Service     | 5006      | `http://localhost:5006`  |
| Angular SPA          | 4200      | `http://localhost:4200`  |
| SQL Server           | 1433      | —                        |
| RabbitMQ AMQP        | 5672      | —                        |
| RabbitMQ Management  | 15672     | `http://localhost:15672` |
| Prometheus \*        | 9090      | `http://localhost:9090`  |
| Grafana \*           | 3000      | `http://localhost:3000`  |
| Jaeger UI \*         | 16686     | `http://localhost:16686` |

\* Only with the `observability` profile.

Loki keeps the logs of all services and has no page of its own. To search them, open Grafana, go to
**Explore** and choose **Loki**. For example, `{service_name="Methy.Gateway"}` shows the gateway's logs.

To find the logs of a failed request, take the `traceId` from the error response. The part between its first
and second hyphen is the trace id: search for `{service_name=~"Methy.+"} | trace_id="<trace id>"`.

---

## Folder Structure

```text
methy/
├── backend/                  # .NET solution — 6 services + 1 shared lib + 8 test projects
│   ├── src/
│   │   ├── Methy.Gateway/
│   │   ├── Methy.Services.Catalog/
│   │   ├── Methy.Services.Ordering/
│   │   ├── Methy.Services.Payment/
│   │   ├── Methy.Services.Notification/
│   │   ├── Methy.Services.Delivery/
│   │   └── Methy.Shared/      # Shared service setup: logging, tracing, metrics, health, API docs
│   └── tests/                 # XUnit test projects, plus integration tests for Catalog
├── frontend/
│   └── methy-app/             # Angular 22 SPA (standalone, Material 3)
│       └── src/app/
│           ├── core/           # Auth interceptor and guards
│           ├── shared/         # Standalone shared components, directives, pipes
│           └── features/       # Feature modules: restaurants, orders, delivery, admin, profile
├── e2e/                       # Playwright .NET end-to-end tests (standalone project)
├── infra/
│   ├── docker/                # Docker Compose V2 + override + RabbitMQ definitions + SQL init
│   ├── k8s/                   # Kubernetes manifests (namespace, deployments, services, ingress)
│   └── observability/         # Prometheus, Grafana, Jaeger configs
├── api/                       # OpenAPI 3.0 YAML stubs (one per service)
├── docs/                      # Architecture docs, ADRs
├── postman/                   # API collections and local environment
├── scripts/                   # setup.ps1, seed-db.ps1, reset.ps1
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

### `dotnet build` fails with version errors

Run `dotnet --version` and verify it shows `10.0.x`. Check `global.json` at the repo root.

### Running Catalog outside Docker

Catalog keeps no connection string in its settings files. Give it one once, with the password from
`infra/docker/.env`:

```powershell
dotnet user-secrets --project backend/src/Methy.Services.Catalog set ConnectionStrings:Default "Server=localhost,1433;Database=methy_catalog;User Id=methy_catalog;Password=<CATALOG_DB_PASSWORD>;TrustServerCertificate=true"
```

### Port conflicts

Stop other services using the ports listed above, or edit the host-side ports in `infra/docker/docker-compose.yml`. Another SQL Server on port 1433 is a common cause.

### Containers from the old service names are still running

The User, Restaurant and Order services were removed or renamed. Clear their containers with `docker compose --project-directory infra/docker up --remove-orphans`.

---

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) for branch naming, commit message conventions, and PR workflow.

---

## License

MIT — see [LICENSE](LICENSE).
