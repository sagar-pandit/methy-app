# Quickstart: Browse Restaurants and Menus

How to check that the finished feature works. Run every command from the repository root, in PowerShell. See the [contracts](./contracts/README.md) and [data model](./data-model.md) for details.

## Prerequisites

- Docker Desktop is running, and `./scripts/setup.ps1` has been run once
- `infra/docker/.env` exists. If it was created before this feature, add the new `CATALOG_DB_PASSWORD` line from `.env.example`

## Start

```powershell
docker compose --project-directory infra/docker --profile observability up --build -d
npm --prefix frontend/methi-app start
```

The stack creates the Catalog database, runs the migrations and loads the sample data before Catalog starts.

## Automated checks

```powershell
dotnet test backend/Methi.slnx                                      # Integration tests need Docker
npm --prefix frontend/methi-app test -- --watch=false --coverage
dotnet test e2e/Methi.E2E.csproj                                    # Needs the stack and the app running
```

All pass, and line coverage is at least 70% for the backend and the frontend.

## Check by hand

| # | Do this | Expect | Covers |
| - | ------- | ------ | ------ |
| 1 | Open `http://localhost:4200` without signing in | 20 restaurants, open ones first, each with name, cuisine and status | Story 1 |
| 2 | Go to the last page and back | 50 restaurants over 3 pages, none repeated. "Next" is disabled on page 3 | Story 1 |
| 3 | Open a restaurant, then refresh | Address, hours, and a menu with ₹ prices, food type and unavailable items in text | Story 2 |
| 4 | Open `/restaurants/00000000-0000-0000-0000-000000000000` | Not found, with a link to the list | Story 3 |
| 5 | Open `/restaurants?page=999` | Empty page, with a way back to the first page | Edge case |
| 6 | Run the request limit check below, then refresh the list | "Too many requests", then the list appears by itself within a minute | Story 3 |
| 7 | Run `docker compose --project-directory infra/docker stop methi-catalog`, then refresh | A plain error with "Try again" | Story 3 |
| 8 | Run the same command with `start` instead of `stop`, wait until it is healthy, then select "Try again" | The list appears without reloading the app | Story 3 |

### Request limit

```powershell
1..125 | ForEach-Object { (Invoke-WebRequest http://localhost:5000/api/v1/restaurants -SkipHttpErrorCheck).StatusCode } | Group-Object -NoElement
```

Expect some 429 responses. If the 60-second window restarted partway through, run it again.

### Sample data can be loaded again

```powershell
./scripts/seed-db.ps1
```

The list still shows 50 restaurants.

### Catalog can only read its database

```powershell
$query = "SELECT HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'SELECT'), HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'INSERT')"
docker compose --project-directory infra/docker exec sql-server /opt/mssql-tools18/bin/sqlcmd -S localhost -U methi_catalog -P "<CATALOG_DB_PASSWORD>" -C -d methi_catalog -Q $query
```

Expect `1` for reading and `0` for adding.

### One request can be traced

1. Open the restaurant list, then open Jaeger at `http://localhost:16686`.
2. Search for `Methi.Gateway`. The newest trace contains spans from both `Methi.Gateway` and `Methi.Services.Catalog`.
3. For a failed request, take the `traceId` from the error response, for example `00-90ba…eeee-0d23…acf9-03`. The part between the first and second hyphen (32 characters) is the trace id. In Grafana, search Loki for `{service_name=~"Methi.+"} | trace_id="<trace id>"`. Searching for the whole `traceId` finds nothing.
