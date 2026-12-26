# Quickstart: check cities end to end

Needs Docker, the .NET 10 SDK and Node.

## Automated

```bash
dotnet test backend/Methi.slnx
```

```bash
cd frontend/methi-app && npm test
```

## By hand

```bash
docker compose --project-directory infra/docker up --build
```

Then, through the gateway ([contract](./contracts/catalog-service.openapi.yml)):

| Do | Expect |
|---|---|
| `GET /api/v1/cities` | 11 cities by name |
| `GET /api/v2/restaurants?cityId=<Pune>` | only Pune restaurants |
| `GET /api/v2/restaurants` | 400 naming `cityId` |
| `GET /api/v1/restaurants` | as before |
| Order from a Bengaluru restaurant to "Mumbai" | the city message; basket kept |
| Same, to "bangalore" | accepted |
| As admin, deactivate Pune | 409 |
| As admin, add "Surat", then deactivate it | listed, then gone |

## Timing

Request the city list and a city's restaurants 100 times each. At least 95 of each answer within
1 second (SC-002).

## Upgrade

Start the stack on `main`, then start this branch on the same volumes. Every restaurant still has
its city, and "Bombay" is accepted for a Mumbai restaurant.
