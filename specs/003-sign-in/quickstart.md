# Quickstart: Checking Sign In

How to prove the finished feature works. Settings are in [contracts/identity.md](./contracts/identity.md) and pages in [contracts/app-pages.md](./contracts/app-pages.md).

## Start

```powershell
# One time on each machine: trust the certificate and write local secrets.
# In a new clone, run ./scripts/setup.ps1 instead: it also installs what the tests need, then runs this.
./scripts/setup-sign-in.ps1

# Only if you ran the stack before this feature: recreate the databases and realm
./scripts/reset.ps1

docker compose --project-directory infra/docker up --build
```

Open `https://localhost:5001`. The sample accounts are in [data-model.md](./data-model.md), and their password is `SAMPLE_USER_PASSWORD` in `infra/docker/.env`.

## Automated checks

The end-to-end tests all come from one address. Before starting the stack for them, raise the request limit with `$env:RateLimit__PermitLimit = 1000000`. On a stack that has served no requests yet, the first few tests can time out; run them again.

If another SQL Server uses port 1433, set `SQL_HOST_PORT` in `infra/docker/.env` to a free one before starting.

```powershell
dotnet test backend/Methy.slnx                        # integration tests need Docker
npm --prefix frontend/methy-app test -- --watch=false
dotnet test e2e/Methy.E2E.csproj                      # needs the stack and `npm start`
docker compose --project-directory infra/docker run --rm k6
```

## By hand

| Check                                                                    | Expected                                                |
| ------------------------------------------------------------------------ | ------------------------------------------------------- |
| Open `http://localhost:5000/restaurants`                                 | Moves to `https://localhost:5001/restaurants`           |
| Browse without signing in                                                | Works as before                                         |
| Sign in as the customer from a restaurant page                           | Back on that page, name in the header                   |
| Developer tools: storage and cookies                                     | No token anywhere. Session cookie is HttpOnly, Secure   |
| Open `/admin` as the customer                                            | No-access page, no sign-in prompt                       |
| Sign out, then open `/profile`                                           | Asked for email and password                            |
| Register a new account                                                   | Signed in, role `customer` only                         |
| Register the same email again                                            | Refused, with a way back to sign-in                     |
| Close and reopen the browser (session restore off)                       | Signed out                                              |
| Enter a wrong password 5 times, then the right one                       | Refused for 1 minute, same message as a wrong password  |
| Sign in, then `docker compose restart methy-gateway`                     | Still signed in                                         |
| End the user's sessions in the console (`https://localhost:8443/admin`)  | Asked to sign in within 5 minutes                       |
| `docker compose stop redis-session`                                      | Restaurants still load. Header says sign-in unavailable |
| `docker compose stop keycloak`, then choose "Sign in"                    | Sign-in problem page. Restaurants still load            |
| `curl -ik https://localhost:5001/api/v1/me`                              | 401                                                     |
| `curl -i -H "Authorization: Bearer abc" http://localhost:5003/api/v1/me` | 401 from Ordering itself                                |
| `POST https://localhost:5001/auth/logout` with a session but no token    | 403, still signed in                                    |

To check the time limits without waiting, set `$env:SignIn__IdleTimeout` or `$env:SignIn__Lifetime` to a short value, such as `00:00:30`, and start the gateway again with `docker compose up -d methy-gateway`. Remove the variable and repeat to restore the limit.

Run the `docker compose` commands above from `infra/docker`.
