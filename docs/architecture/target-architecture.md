# Methi Target Architecture

**Status**: Approved 2026-12-22. **Target design, partly built.** Build steps 1 and 2 are built:
browsing restaurants, and signing in. Of step 3, placing and paying for an order, and the restaurant's
answer, capture and kitchen (without the reminder, "cannot complete" and refunds) are built, and so is
managing restaurants and menus. Delivery
and Notification have no business endpoints yet.

Decisions are recorded in the ADRs listed at the end.

## Load target

**1,000 visitors arriving per minute**, with a 3x peak. That is about 200 orders per minute. The
figures below follow from these assumptions: 20 API calls and 10 minutes per visit, 20% of visitors
order, 40-minute deliveries, one driver per order, one location update every 5 seconds.

| Load                      | Average  | Peak     |
| ------------------------- | -------- | -------- |
| Customer API requests     | ~330/s   | ~1,000/s |
| Driver location updates   | ~1,600/s | ~4,800/s |
| Total through the gateway | ~1,900/s | ~5,800/s |
| Customers online          | ~10,000  | ~30,000  |
| New orders                | ~3/s     | ~10/s    |
| Orders in progress        | ~8,000   | ~24,000  |

The load test in build step 5 passes at 5,800 requests/s with 95% of API responses under 1 second,
fewer than 1% errors, and no lost or duplicated orders. If one laptop cannot reach that rate, record
the highest rate that meets the other limits and the first bottleneck.

1,000 _orders_ per minute would be about 1.4 million orders a day. That is not the target. If it ever
becomes one, location tracking moves out of Delivery into its own service.

## System

```mermaid
flowchart LR
  WEB[Angular: customer, restaurant, admin] -->|cookie, WebSocket| GW[Gateway / BFF: YARP]
  DRV[Simulated driver client] -->|token| GW
  WEB & DRV -->|login| KC[Keycloak]
  GW -->|tokens| KC
  GW --> SR[(Session Redis)]
  PSP[Mock payment provider] -->|signed webhook| GW
  GW --> C[Catalog] & O[Ordering] & P[Payment] & D[Delivery] & N[Notification]
  P -->|authorise, capture, refund| PSP
  C & O & P & D <-->|commands and events| MQ[[RabbitMQ]]
  MQ --> N
  D & N --> TR[(Realtime Redis)]
```

Not drawn: each service has its own database, and Keycloak has one too.

## Services

| Service      | Owns                                                                                              |
| ------------ | ------------------------------------------------------------------------------------------------- |
| Gateway/BFF  | Routing, login session, CSRF protection, rate limits, serving the Angular app. No business logic. |
| Catalog      | Cities, restaurants, menus, prices, opening hours, restaurant staff                               |
| Ordering     | Cart, checkout, saved addresses and contact details, order state, saga, deadlines                 |
| Kitchen      | A module inside Ordering: restaurant acceptance, preparation, ready status                        |
| Payment      | Authorise, capture, void, refund, reconciliation                                                  |
| Delivery     | Drivers, assignment, live location                                                                |
| Notification | Live order updates and email                                                                      |

Keycloak owns accounts and roles. There is no User service.

## Communication

- Browsers and the driver client talk only to the gateway.
- Services never call each other. They exchange messages over RabbitMQ:
  - **Commands** have one receiver, for example `CapturePayment`.
  - **Events** have any number of subscribers, for example `OrderCancelled`.
- REST paths use `/api/v1/<resource>`, unchanged between gateway and service.
- REST contracts are OpenAPI. Message and SignalR contracts are AsyncAPI.

Data copied between services:

| Data                                 | Source   | Kept by                |
| ------------------------------------ | -------- | ---------------------- |
| Menu items and prices                | Catalog  | Ordering               |
| Restaurant opening hours and address | Catalog  | Ordering               |
| City name and alternative names      | Catalog  | Ordering               |
| Restaurant staff                     | Catalog  | Ordering, Notification |
| Customer email                       | Ordering | Notification           |
| Pickup and drop-off addresses        | Ordering | Delivery               |

Each service receives only the personal data it needs. Menu items, restaurant details and staff
records are versioned. Removals are marked inactive, never deleted. Catalog can republish
everything so that a copy can be rebuilt.

## Messages

Names are proposals until the AsyncAPI contracts fix them. Every message type has at least one
consumer.

| Message                                                                         | From     | To                     |
| ------------------------------------------------------------------------------- | -------- | ---------------------- |
| `MenuChanged`, `RestaurantChanged`                                              | Catalog  | Ordering               |
| `StaffChanged`                                                                  | Catalog  | Ordering, Notification |
| `AuthorisePayment`, `CapturePayment`, `VoidPayment`, `RefundPayment` (commands) | Ordering | Payment                |
| `PaymentAuthorised`, `PaymentDeclined`, `PaymentCaptured`, `CaptureFailed`      | Payment  | Ordering               |
| `PaymentVoided`, `PaymentRefunded`                                              | Payment  | Ordering               |
| `OrderAwaitingRestaurant`                                                       | Ordering | Notification           |
| `OrderConfirmed`, `OrderReady`, `OrderCancelled`, `OrderClosed`                 | Ordering | Delivery, Notification |
| `DriverAssigned`, `DriverUnassigned`, `PickedUp`, `Delivered`, `DeliveryFailed` | Delivery | Ordering, Notification |

## Order flow

```mermaid
sequenceDiagram
  actor C as Customer
  actor R as Restaurant
  participant O as Ordering
  participant P as Payment
  participant D as Delivery
  C->>O: Checkout (idempotency key, payment token)
  O-->>C: 202 Accepted, order pending
  O--)P: AuthorisePayment (payment token)
  P--)O: PaymentAuthorised
  R->>O: Accept order
  O--)P: CapturePayment
  P--)O: PaymentCaptured
  Note over O: Preparation starts only now
  O--)D: OrderConfirmed
  D--)O: DriverAssigned, PickedUp, Delivered
```

HTTP calls pass through the gateway, which is left out here. Dashed arrows with open heads are
RabbitMQ messages. Message names are proposals until the AsyncAPI contracts fix them.

## Order states

```mermaid
stateDiagram-v2
  [*] --> PendingPayment
  PendingPayment --> AwaitingRestaurant: authorised
  PendingPayment --> Cancelled: declined, timeout or customer cancels
  AwaitingRestaurant --> Capturing: accepted
  AwaitingRestaurant --> Cancelled: rejected, timeout or customer cancels (void)
  Capturing --> Preparing: captured
  Capturing --> Cancelled: capture failed (void)
  Preparing --> Ready: food ready
  Preparing --> OutForDelivery: picked up before marked ready
  Preparing --> Cancelled: no driver, restaurant cannot complete or admin cancels (refund)
  Ready --> OutForDelivery: picked up
  Ready --> Cancelled: no driver or admin cancels (refund)
  OutForDelivery --> Delivered
  OutForDelivery --> DeliveryFailed: admin decides refund
  Delivered --> [*]
  Cancelled --> [*]
  DeliveryFailed --> [*]
```

- Only Ordering changes order state.
- A customer can cancel only before capture starts.
- Driver assignment runs alongside `Preparing` and `Ready`, so it is not an order state.
- If a driver drops out or goes silent before pickup, Delivery releases them and searches again,
  and Ordering restarts the driver-search deadline. Assignment messages carry a number, so an older
  one cannot override a newer one.
- An admin can cancel and refund an order in `Preparing` or `Ready`, and close one that is stuck in
  `OutForDelivery` as `Delivered` or `DeliveryFailed`.

## Deadlines

Every waiting state has a limit. These are starting values, kept in configuration.

| Waiting for                       | Limit                       | Owner    | When it passes                          |
| --------------------------------- | --------------------------- | -------- | --------------------------------------- |
| One call to the payment provider  | 10 seconds                  | Payment  | Result is unknown: retry or check       |
| Unknown payment result            | Checked every minute        | Payment  | Ask the provider                        |
| Payment authorisation             | 5 minutes                   | Ordering | Cancel and void                         |
| Restaurant response               | 8 minutes, reminder at 90 s | Ordering | Cancel and void                         |
| Capture result                    | 5 minutes                   | Ordering | Alert an admin; order stays `Capturing` |
| Driver answering an offer         | 50 seconds                  | Delivery | Offer to the next driver                |
| Driver search                     | 15 minutes                  | Ordering | Cancel and refund                       |
| Assigned driver silent, no pickup | 2 minutes                   | Delivery | Release the driver, restart the search  |
| Pickup, counted from confirmation | 45 minutes                  | Ordering | Alert an admin                          |
| Delivery, counted from pickup     | 45 minutes                  | Ordering | Alert an admin                          |

- Each owner stores its deadlines in its own database, and a background worker checks them.
- Code reads time through `TimeProvider`, so tests can move the clock instead of waiting.
- The pickup limit does not restart when a driver is replaced, so repeated drop-outs still reach an
  admin.
- Two values follow published practice. Uber Eats cancels an order not accepted within
  [11.5 minutes](https://developer.uber.com/docs/eats/guides/order-integration) and can call the
  restaurant after 90 seconds; DoorDash allows
  [3 to 8 minutes](https://developer.doordash.com/docs/marketplace/how_to/order_integration). DoorDash
  drivers get [50 seconds](https://help.doordash.com/dashers/s/article/How-to-Accept-an-Order) to
  accept an offer. The other values are our own judgement.

## Failure handling

| Scenario                                  | Handling                                                             |
| ----------------------------------------- | -------------------------------------------------------------------- |
| Customer clicks Pay twice                 | Idempotency key with a unique database constraint                    |
| Price changed or item sold out            | Checkout is rejected and the customer confirms the new basket        |
| Payment call times out                    | Outcome is unknown: retry with the same key, check with the provider |
| Payment succeeds after the order expired  | Void or refund                                                       |
| Cancellation arrives before authorisation | Payment records it and voids any late authorisation                  |
| Payment webhook is lost                   | Scheduled reconciliation with the provider                           |
| Capture result unknown                    | Order stays `Capturing` until Payment confirms; admin alerted        |
| Refund fails                              | Retry, then add to an admin list                                     |
| RabbitMQ is down                          | Messages wait in the outbox                                          |
| Message arrives twice or out of order     | Inbox deduplication, and state rules that reject invalid changes     |
| Message arrives before it can apply       | Retried after a delay, not dropped                                   |
| Message keeps failing                     | Dead-letter queue                                                    |
| Published message reaches no queue        | Mandatory publish; the row stays unsent and raises an alert          |
| Restaurant cannot complete an order       | Cancel and refund                                                    |
| Driver drops out before pickup            | Release and search again                                             |
| Driver never picks up                     | Pickup deadline, then an admin decides                               |
| No update after pickup                    | Delivery deadline, then an admin decides                             |
| Two drivers accept one job                | `rowversion` check; the loser is told                                |
| Customer cancels as restaurant accepts    | `rowversion` check; one change wins                                  |

## Data

- One SQL Server locally, with a separate database and login per service.
- Each service that publishes messages has an outbox table; each consumer has an inbox table.
- Outbox workers lock the rows they claim, publish persistent messages with the mandatory flag and
  publisher confirms, and then mark rows as sent. Queues are durable and declared first.
- Migrations run as a separate deployment step, never at service startup.

## Security

- Browser: HTTP-only session cookie held with the gateway. No tokens in browser storage.
- Services validate the JWT and check ownership themselves, not only at the gateway.
- One origin: the gateway serves Angular. State-changing requests need CSRF protection.
- WebSocket connections check the request origin.
- Payment webhooks are signature-checked. Card numbers never reach Methi.
- Gateway replicas share session storage and cookie encryption keys.

## Live updates

- SignalR over WebSockets only, with negotiation skipped, so no sticky sessions are needed.
- Order updates come from the Notification hub; driver location comes from the Delivery hub.
- A customer can subscribe only to their own orders, restaurant staff only to their restaurant.
- Clients reload state through the API after reconnecting.
- Latest driver location lives in Redis, with occasional points saved to SQL Server.
  Location updates do not go through RabbitMQ.

## Deployment and observability

- Docker Compose for daily work, Minikube for Kubernetes.
- Gateway API or a maintained ingress controller, sending all traffic to the gateway.
- At least two replicas of each service in load tests.
- Serilog, Jaeger and Prometheus as in the constitution. Trace context travels in message headers.
- Liveness checks the process; readiness checks its database and broker.
- SQL Server failover and a RabbitMQ cluster are explained, not built.

## Build order

1. Gateway, Catalog and Angular restaurant browsing (built)
2. Keycloak login (built)
3. Ordering and Payment with outbox, saga and refunds (placing and paying built; restaurant answers,
   capture, cancellation and refunds still to come)
4. Delivery with simulated drivers and live tracking
5. Load tests at 5,800 requests/s

Failure tests (duplicate payment, late webhook, broker outage, driver race) are written with the
step that introduces the risk.

## Accepted limits

- Food may be cooked when no driver is available, because the search starts after capture.
- Out of scope: restaurant and driver payouts, tax, promotions, reviews, route optimisation.
- The driver client is simulated. A real one would be a native app for background location.
- The load figures are estimates until the load test in step 5.

## Testing

Unit tests run without Docker. Integration tests start real SQL Server and RabbitMQ containers. See
[ADR-007](adr-007-integration-tests-with-containers.md).

## Basis

The closest reference is the FTGO example from Chris Richardson's _Microservices Patterns_
([service design](https://docs.google.com/document/d/1GM9ziaa5yOJsHJRa_Cnhvnugl3oOBmjs3rMM3p0Ialk/export?format=pdf)):
order saga, payment authorisation and separate restaurant and delivery concerns. Also compared:
[DoorDash order workflows](https://careersatdoordash.com/blog/building-reliable-workflows-cadence-as-a-fallback-for-event-driven-processing/),
[.NET eShop](https://github.com/dotnet/eShop) (RabbitMQ and YARP) and the
[IETF guidance for browser apps](https://datatracker.ietf.org/doc/draft-ietf-oauth-browser-based-apps/) (BFF).
Dropping the User service, keeping Kitchen inside Ordering and using no direct service calls are
our own judgement.

## Flows

Detailed flowcharts are in [flows/](flows/README.md).

## Decision records

- [ADR-001: Service boundaries](adr-001-service-boundaries.md)
- [ADR-002: Keycloak and a BFF](adr-002-identity-and-bff.md)
- [ADR-003: Messaging with outbox and inbox](adr-003-messaging-outbox-inbox.md)
- [ADR-004: Order saga and payment flow](adr-004-order-saga-and-payment.md)
- [ADR-005: Data ownership](adr-005-data-ownership.md)
- [ADR-006: Live updates and driver location](adr-006-live-updates-and-location.md)
- [ADR-007: Integration tests with containers](adr-007-integration-tests-with-containers.md)
