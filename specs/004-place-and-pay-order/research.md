# Research: Place and Pay for an Order

## R1. Where the messaging code lives

**Decision**: A new library, `Methy.Messaging`, holds the message records, the outbox and inbox
entities, the publisher and consumer workers, the queue declarations and the replay command.
Catalog, Ordering and Payment reference it.

**Reason**: Three services need exactly the same delivery rules. Putting it in `Methy.Shared` would
give the gateway RabbitMQ and EF Core. The message records are the code form of the AsyncAPI file, so
sharing them stops the two ends drifting apart.

**Rejected**: MassTransit (ADR-003). A copy of the code in each service.

## R2. Exchanges and queues

**Decision**: One topic exchange, `methy.events`, and one direct exchange, `methy.commands`. One
durable queue per consuming service: `methy.ordering`, `methy.payment`, `methy.notification` and
`methy.delivery`. Every service declares the whole topology when it connects, from one class, before
it publishes. `definitions.json` keeps only the virtual host.

**Reason**: A message must always have a queue, whichever service starts first, and tests use the same
declarations as the local stack. Notification and Delivery do not read yet, so their messages expire
after 24 hours.

**Rejected**: Declaring in `definitions.json`: tests would need a second copy. A queue per message type:
more queues for no gain at this size.

## R3. Outbox

**Decision**: A service writes an outbox row in the same `SaveChanges` as its data. A background worker
takes up to 50 unsent rows with `UPDLOCK, READPAST` inside a transaction, publishes them persistent and
mandatory with publisher confirms, and marks them sent. It looks every 250 ms. A row that no queue
accepts stays unsent and is logged and counted. The body of a row that carries a payment reference is
cleared once it is sent.

**Reason**: Several copies of a service can run without publishing the same row at once. A crash after
publishing sends the message again, which the inbox handles.

## R4. Inbox and handlers

**Decision**: Each handler changes the database context only. The consumer then adds an inbox row with
the message id and saves once. A message whose id is already there is acknowledged and skipped. A
handler returns "done" or "retry later" (the message arrived early).

**Reason**: One save is one transaction, so the change, the inbox row and any new outbox rows succeed
or fail together.

## R5. Retries, dead letters and replay

**Decision**: A message that fails or arrives early is copied to a retry queue and acknowledged. There
are three retry queues per service, waiting 5 seconds, 30 seconds and 5 minutes, and each returns its
messages to the service's queue. Three attempts use each step. After the ninth failure the message goes
to the service's dead-letter queue, which is logged and counted. A message that cannot be read goes
there at once. Running a service with `--replay-dead-letters` moves them back.

**Reason**: About 16 minutes of retries covers a restart of a database. One queue per delay avoids a
short delay being stuck behind a long one.

**Rejected**: A delayed-message plugin: one more thing to install. Rejecting without a delay: a busy
loop.

## R6. Payment and the mock provider

**Decision**: Handling `AuthorisePayment` only stores a payment as `Pending`. A worker in Payment calls
the provider, with the order id as idempotency key and a 10-second limit. No answer leaves it `Pending`
and it is checked again after a minute. `VoidPayment` marks the payment to be released; the worker does
it. The provider is a class behind `IPaymentProvider` that keeps what it has authorised in its own
table. The test references are `tok_approve`, `tok_decline`, `tok_late` (records the approval, then
answers too slowly) and `tok_no_answer`. `AuthorisePayment` carries the order's payment time limit, and
a payment not yet tried after it is never tried.

**Reason**: One path serves first attempts and retries, and no database transaction is open while the
provider is called. A table keeps the mock truthful after a restart.

**Rejected**: A separate provider container: needed only for webhooks, which come later behind the same
interface. Calling the provider inside the message handler: a slow provider would block the queue.

## R7. Checkout

**Decision**: `POST /api/v1/orders` needs an `Idempotency-Key` header. Ordering stores the key with a
hash of the request, unique per customer. The same key and request returns the first order; the same key
with another request is refused with 422. The request repeats what the customer saw: restaurant, items,
quantities and prices. It is refused with 409 and a `code` if it differs from the basket or the menu
copy. The app makes a new key whenever the request body changes.

**Reason**: The server can tell a retry from a new order, and never charges a price the customer did not
see. The unique index settles two requests that arrive together.

## R8. Menu copy

**Decision**: Catalog raises a version on a restaurant or menu item when it changes, and publishes
`RestaurantChanged` (details and opening hours) or `MenuChanged` (the changed items, each with its
version). Ordering applies a part if its version is not older than the copy's. A republish sends every
restaurant and all its items. It runs as a Compose step after the sample data
(`methy-catalog --republish`) and as an administrator request.

**Reason**: Each message is complete on its own, so order of arrival does not matter. The sample data is
inserted by script, so something has to announce it.

**Rejected**: Publishing at every service start: several copies would all do it.

## R9. Time limits

**Decision**: An order stores `DeadlineAt`. A worker in Ordering looks every second and cancels expired
orders. A `rowversion` column settles a race with a payment result. Time comes from `TimeProvider`.

## R10. Databases

**Decision**: `methy_ordering` and `methy_payment`, each with a login that may read and write data only.
Catalog's login also gets write access. Migrations run as Compose steps with `sa`, like Catalog's. The
scaffold's `methy` database is no longer used by these services.

## R11. Gateway and the app

**Decision**: New routes send `/api/v1/basket` and `/api/v1/orders` to Ordering and `/api/v1/admin` to
Catalog, all needing a session. The existing request-forgery check and rate limit apply. An open order
page asks again every 3 seconds until the order is cancelled, which is 20 requests a minute against a
limit of 120.

**Rejected**: SignalR: it comes with live updates in a later step.

## R12. Traces and metrics

**Decision**: The outbox row keeps the current `traceparent`. The publisher sends it as a header and the
consumer continues the trace. Counters cover messages published, handled, retried and dead-lettered,
unroutable rows, orders by status and payment results.

## R13. Tests

**Decision**: Rules (opening hours, basket, checkout, order and payment states) are tested without
containers. Messaging, each service and the whole saga are tested with SQL Server and RabbitMQ
containers. The saga tests run Ordering and Payment in one test process, which are two programs with a
class called `Program`, so the test project refers to them by alias.
