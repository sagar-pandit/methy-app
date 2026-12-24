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

All specs contain only a `/health` endpoint (scaffolding phase). Domain-specific endpoints will be added during Phase 2+.

## Validation

CI checks every contract with [Spectral](https://github.com/stoplightio/spectral), using the rules in
`.spectral.yaml`. Name OpenAPI files `*.openapi.yml` and AsyncAPI files `*.asyncapi.yml` so they are
included. To run the same check, use the command in [CONTRIBUTING.md](../CONTRIBUTING.md).
