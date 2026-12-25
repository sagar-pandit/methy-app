# Data Model: Sign In

Methy adds no tables of its own. Accounts are in Keycloak and sessions are in Redis.

## Account (held by Keycloak)

| Field      | Rules                                                              |
| ---------- | ------------------------------------------------------------------ |
| id         | UUID. The `sub` claim. Other services will refer to users by it    |
| email      | Required, unique, also the sign-in name                            |
| first name | Required                                                           |
| last name  | Required                                                           |
| password   | At least 12 characters, not the email address. Stored only as hash |
| roles      | One or more of the four below                                      |
| enabled    | A disabled account cannot sign in or renew a session               |

## Roles

| Role               | How an account gets it                  |
| ------------------ | --------------------------------------- |
| `customer`         | Automatically on registration           |
| `restaurant-staff` | Sample data or the Keycloak console     |
| `driver`           | Sample data or the Keycloak console     |
| `admin`            | Sample data or the Keycloak console     |

`admin` is a role inside Methy. It does not give access to the Keycloak console, which has its own bootstrap account.

## Sample accounts

All use the password in `SAMPLE_USER_PASSWORD`.

| Email                  | Roles                |
| ---------------------- | -------------------- |
| `customer@methy.local` | customer             |
| `staff@methy.local`    | restaurant-staff     |
| `driver@methy.local`   | driver               |
| `admin@methy.local`    | admin                |
| `multi@methy.local`    | customer, driver     |

## Session (Redis, one per signed-in browser)

| Field         | Meaning                                                   |
| ------------- | --------------------------------------------------------- |
| key           | Random. The only thing the cookie carries (encrypted)     |
| claims        | `sub`, `name`, `email`, `roles`                           |
| access token  | Sent to services. Lasts 5 minutes                         |
| refresh token | Used to renew. Never leaves the gateway                   |
| ID token      | Used only for sign-out                                    |
| signed_in_at  | Start of the 10-hour limit                                |
| expiry        | 30 minutes after the last request that used the session   |

```mermaid
stateDiagram-v2
  [*] --> Active: sign in
  Active --> Active: request, or tokens renewed
  Active --> [*]: sign out
  Active --> [*]: 30 minutes idle
  Active --> [*]: 10 hours after sign-in
  Active --> [*]: renewal refused (disabled, or ended by an admin)
```

Closing the browser drops the cookie. The entry in Redis then expires by itself.

## Cookies

| Cookie                 | Readable by scripts | Settings                       | Holds                   |
| ---------------------- | ------------------- | ------------------------------ | ----------------------- |
| `__Host-methy-session` | No                  | Secure, SameSite=Lax, no expiry | Encrypted session key   |
| `__Host-methy-csrf`    | No                  | Secure, SameSite=Strict        | Antiforgery secret      |
| `XSRF-TOKEN`           | Yes                 | Secure, SameSite=Strict        | Antiforgery request token |

The handler's own short-lived cookies for the redirect to Keycloak and back are left at their defaults.

## Access token claims services rely on

| Claim            | Value                                 |
| ---------------- | ------------------------------------- |
| `iss`            | `https://localhost:8443/realms/methy` |
| `aud`            | includes `methy-api`                  |
| `sub`            | account id                            |
| `name`, `email`  | from the account                      |
| `roles`          | array of role names                   |
| `exp`            | at most 5 minutes after issue         |
