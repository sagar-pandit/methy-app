# Quickstart: Place and Pay for an Order

## Start

```powershell
./scripts/setup-sign-in.ps1
docker compose --project-directory infra/docker up -d --build --wait
```

If you have run Methi before, the new databases are created by `sql-init` on the next start. Open
<https://localhost:5001>. Accounts: `customer@methi.local` and `admin@methi.local`, with the password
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

Sign in as `admin@methi.local`, then in the browser console:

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
docker compose --project-directory infra/docker stop methi-payment
docker compose --project-directory infra/docker start methi-payment
```

Move dead letters back to their queue:

```powershell
docker compose --project-directory infra/docker run --rm methi-ordering --replay-dead-letters
```

## Automated checks

```powershell
dotnet test backend/Methi.slnx                     # needs Docker for the integration tests
cd frontend/methi-app; npm test -- --watch=false
dotnet test e2e/Methi.E2E.csproj                   # needs the whole local stack and the dev server
```

Start the stack for the end-to-end tests with `$env:RateLimit__PermitLimit = 1000000`, and the dev
server with `npm --prefix frontend/methi-app start`.

## Results

Run on 2026-12-26 against a stack started from empty (a Compose project of its own, so that existing
data was not touched).

| Check                                        | Result                                                     |
| -------------------------------------------- | ---------------------------------------------------------- |
| `up -d --build --wait`                       | Passes                                                     |
| End-to-end and accessibility tests           | All 78 pass; see the note on page loads below              |
| "Approves"                                   | Waiting for the restaurant after 2 to 4 seconds            |
| "Declines"                                   | Cancelled after 2 seconds; the item is back in the basket  |
| Item from another restaurant                 | Refused until the customer agrees to replace the basket    |
| "Answers late"                               | Waiting for the restaurant after about 75 seconds          |
| "Never answers"                              | Cancelled after 5 minutes                                  |
| No answer from the restaurant                | Cancelled after 8 minutes, money released within 10 more s |
| RabbitMQ stopped, then started               | Order accepted while stopped, processed afterwards         |
| Payment stopped, then started                | Order accepted while stopped, paid afterwards              |
| `--replay-dead-letters` (ordering, payment)  | Runs; there was nothing to replay                          |

Found and fixed while running these:

- `up --wait` reported failure, because no service waited for the job that announces the sample menus.
- Payment called its provider for one order at a time, so one unanswered call delayed everyone else.
- "Place order" stayed usable while the new prices were loading after a refusal.
- "Add to basket" had a spoken name that did not contain its visible words.

The one-second page-load check of feature 002 can fail when all end-to-end test classes run at once on
a machine with 8 GB of memory. Run alone, every load took under 0.25 seconds.
