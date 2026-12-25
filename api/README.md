# API Contracts

This directory contains OpenAPI 3.0 specifications for all Methy platform microservices.

## Files

| File                               | Service              | Port |
| ---------------------------------- | -------------------- | ---- |
| `gateway.openapi.yml`              | API Gateway          | 5001 |
| `catalog-service.openapi.yml`      | Catalog Service      | 5002 |
| `ordering-service.openapi.yml`     | Ordering Service     | 5003 |
| `payment-service.openapi.yml`      | Payment Service      | 5004 |
| `notification-service.openapi.yml` | Notification Service | 5005 |
| `delivery-service.openapi.yml`     | Delivery Service     | 5006 |

## Current Status

The gateway contract describes signing in and out, `/api/v1/session`, `/api/v1/me`, and browsing
restaurants and menus. Catalog's describes browsing and `/health/ready`, and Ordering's describes
`/api/v1/me`. The other contracts contain only `/health`; their endpoints are added with their features.

The gateway and Ordering are reached differently. Browsers hold a session cookie with the gateway,
which adds the access token. A service takes a `Bearer` access token from Keycloak.

## Validation

CI checks every contract with [Spectral](https://github.com/stoplightio/spectral), using the rules in
`.spectral.yaml`. Name OpenAPI files `*.openapi.yml` and AsyncAPI files `*.asyncapi.yml` so they are
included. To run the same check, use the command in [CONTRIBUTING.md](../CONTRIBUTING.md).
