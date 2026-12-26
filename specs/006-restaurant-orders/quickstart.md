# Quickstart: check restaurant order handling

## Prerequisites

The local stack as in the root `README.md`. Recreate the Keycloak volume once, so the sample staff
user gets its fixed id.

```bash
docker compose --project-directory infra/docker up --build -d
```

Sample users: `customer@methi.local`, `staff@methi.local` (linked to one sample restaurant),
`admin@methi.local`. Paths and bodies: [contracts/](./contracts/).

## Scenarios

| # | Do | Expect |
|---|---|---|
| 1 | Customer orders with "Approves"; staff list orders | the order, no address or phone |
| 2 | Staff accept | `Capturing`, then `Preparing` within 5 seconds |
| 3 | Staff accept again | 200, same state, one capture |
| 4 | Staff mark ready, twice | `Ready`, one announcement |
| 5 | Another order; staff reject | cancelled, payment released, basket not restored |
| 6 | Reject an accepted order | 409 |
| 7 | Order with a capture that fails; accept | cancelled, released, basket restored |
| 8 | Capture that answers late; accept | `Preparing` after about a minute, captured once |
| 9 | Capture that never answers; accept | `Capturing`; after 5 minutes an error log and the counter |
| 10 | Admin removes the staff member | staff requests 403 within 10 seconds |
| 11 | Staff of another restaurant opens the order | 404 |
| 12 | Upgrade: place orders on `main`, then start this branch | old waiting orders appear in the queue |

## Tests

```bash
dotnet test backend/Methi.slnx
```

```bash
cd frontend/methi-app && npm test && npm run lint && npm run build
```

```bash
dotnet test e2e/Methi.E2E.csproj
```
