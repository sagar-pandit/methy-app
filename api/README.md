# API Contracts

This directory contains OpenAPI 3.0 specifications for all Methy platform microservices.

## Files

| File                               | Service              | Port |
| ---------------------------------- | -------------------- | ---- |
| `gateway.openapi.yml`              | API Gateway          | 5000 |
| `catalog-service.openapi.yml`      | Catalog Service      | 5002 |
| `ordering-service.openapi.yml`     | Ordering Service     | 5003 |
| `payment-service.openapi.yml`      | Payment Service      | 5004 |
| `notification-service.openapi.yml` | Notification Service | 5005 |
| `delivery-service.openapi.yml`     | Delivery Service     | 5006 |

## Current Status

The gateway and Catalog contracts describe browsing restaurants and menus, and Catalog's also has
`/health/ready`. The other contracts contain only `/health`; their endpoints are added with their features.

## Validation

CI checks every contract with [Spectral](https://github.com/stoplightio/spectral), using the rules in
`.spectral.yaml`. Name OpenAPI files `*.openapi.yml` and AsyncAPI files `*.asyncapi.yml` so they are
included. To run the same check, use the command in [CONTRIBUTING.md](../CONTRIBUTING.md).
