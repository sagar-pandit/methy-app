# Quickstart: Place and Pay for an Order

## Start

```powershell
./scripts/setup-sign-in.ps1
docker compose --project-directory infra/docker up -d --build --wait
```

If you have run Methy before, the new databases are created by `sql-init` on the next start. Open
<https://localhost:5001>. Accounts: `customer@methy.local` and `admin@methy.local`, with the password
in `infra/docker/.env` (`SAMPLE_USER_PASSWORD`).

## Check by hand

| Step                                                                      | Expected                                                    |
| ------------------------------------------------------------------------- | ----------------------------------------------------------- |
| Sign in as the customer, open an open restaurant, add two items           | The basket shows both and the total                         |
| Add an item from another restaurant                                       | Asked whether to replace the basket                         |
| Check out with an address, a 10-digit number and "Approves"               | Order waits for payment, then for the restaurant            |
| Wait 8 minutes                                                            | Cancelled: the restaurant did not respond. Money released   |
| Order with "Declines"                                                     | Cancelled: payment declined. The items are back             |
| Order with "Answers late"                                                 | Waits for payment about a minute, then for the restaurant   |
| Order with "Never answers"                                                | Cancelled after 5 minutes                                   |

## Change a price as an administrator

Sign in as `admin@methy.local`, then in the browser console:

```js
const token = document.cookie.match(/XSRF-TOKEN=([^;]+)/)[1];
await fetch('/api/v1/admin/menu-items/<itemId>', {
  method: 'PATCH',
  headers: { 'Content-Type': 'application/json', 'X-XSRF-TOKEN': decodeURIComponent(token) },
  body: JSON.stringify({ price: 199 }),
});
```

A customer who has the old price on screen is refused and shown both prices.

## Break something

```powershell
docker compose --project-directory infra/docker stop rabbitmq   # place an order: it is accepted
docker compose --project-directory infra/docker start rabbitmq  # it is then processed
docker compose --project-directory infra/docker stop methy-payment
docker compose --project-directory infra/docker start methy-payment
```

Move dead letters back to their queue:

```powershell
docker compose --project-directory infra/docker run --rm methy-ordering --replay-dead-letters
```

## Automated checks

```powershell
dotnet test backend/Methy.slnx                     # needs Docker for the integration tests
cd frontend/methy-app; npm test -- --watch=false
dotnet test e2e/Methy.E2E.csproj                   # needs the whole local stack
```
