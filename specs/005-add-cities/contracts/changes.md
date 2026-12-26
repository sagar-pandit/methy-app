# Changes to existing contracts

**Orders** (`api/ordering-service.openapi.yml`, `api/gateway.openapi.yml`): `POST /api/v1/orders`
can answer 409 with `code: delivery-city-mismatch` and
`city`, the name of the city the restaurant delivers in.

**Messages** (`api/messaging.asyncapi.yml`): `RestaurantChanged` gains optional `cityAliases`, an
array of up to 5 strings of 1 to 100 characters. Version 0.1.0 becomes 0.2.0.

**Gateway**: public, rate-limited routes to Catalog for `/api/v1/cities` and `/api/v2/restaurants`.
`/api/v1/admin/**` is already routed, with sign-in and CSRF protection.

**Checkout page**: for the new code it says "This restaurant delivers only in <city>. Change the
delivery city."
