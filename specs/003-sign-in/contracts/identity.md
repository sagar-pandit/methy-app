# Identity Contract

The settings `infra/docker/keycloak/methy-realm.json` must contain. The gateway and services depend on them.

## Realm `methy`

| Setting                     | Value                                              |
| --------------------------- | -------------------------------------------------- |
| Display name                | `Methy`                                            |
| Theme                       | Keycloak default                                   |
| User registration           | On                                                 |
| Email as username           | On                                                 |
| Email verification          | Off                                                |
| Forgot password             | Off                                                |
| Remember me                 | Off                                                |
| Password policy             | `length(12) and notEmail and notUsername`          |
| Realm roles                 | `customer`, `restaurant-staff`, `driver`, `admin`  |
| Default role for new users  | `customer`                                         |
| Access token lifespan       | 300 s                                              |
| SSO session idle / maximum  | 2160 s / 36000 s                                   |
| Events                      | Saved, login and admin events                      |

## Lockout

| Setting                      | Value     |
| ---------------------------- | --------- |
| Brute force protection       | On        |
| Permanent lockout            | Off       |
| Max login failures           | 5         |
| Wait strategy                | Multiples |
| Wait increment               | 60 s      |
| Max wait                     | 900 s     |
| Failure reset time           | 43200 s   |
| Quick login check            | 0 ms      |

## Client `methy-gateway`

| Setting                  | Value                                                                      |
| ------------------------ | -------------------------------------------------------------------------- |
| Type                     | Confidential. Secret `${GATEWAY_CLIENT_SECRET}`                            |
| Flows                    | Standard flow only. No password grant, implicit flow or service account    |
| PKCE                     | Required, S256                                                             |
| Redirect URIs            | `https://localhost:5001/signin-oidc`, `https://localhost:4200/signin-oidc` |
| Post-logout redirect URIs | The same two hosts with `/signout-callback-oidc`                          |
| Scopes                   | `openid profile email`                                                     |

## Token mappers

| Mapper           | Adds                                   | To                        |
| ---------------- | -------------------------------------- | ------------------------- |
| Audience         | `methy-api` in `aud`                   | Access token              |
| Realm roles      | `roles`, a list                        | Access token and ID token |

## Secrets, from `infra/docker/.env`

| Variable                  | Used by                                |
| ------------------------- | -------------------------------------- |
| `KEYCLOAK_ADMIN_PASSWORD` | Keycloak console, user `admin`         |
| `KEYCLOAK_DB_PASSWORD`    | Keycloak's SQL login                   |
| `GATEWAY_CLIENT_SECRET`   | Realm import and gateway               |
| `SESSION_REDIS_PASSWORD`  | Session Redis and gateway              |
| `SAMPLE_USER_PASSWORD`    | Realm import and end-to-end tests      |
