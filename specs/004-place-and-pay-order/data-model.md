# Data Model: Place and Pay for an Order

No service reads another's database. Money is in Indian rupees.

## Shared by every publisher and consumer

| Table            | Fields                                                                                                   |
| ---------------- | -------------------------------------------------------------------------------------------------------- |
| `OutboxMessages` | `Sequence` (key), `MessageId`, `Type`, `Exchange`, `RoutingKey`, `Payload`, `IsSensitive`, `TraceParent`, `CreatedAt`, `SentAt` |
| `InboxMessages`  | `MessageId` (key), `ProcessedAt`                                                                         |

## Input rules

These apply to requests and are enforced again by column sizes.

| Field | Rule |
| --- | --- |
| `Orders.AddressLine`, `CustomerDetails.AddressLine` | 1 to 200 characters |
| `Orders.City`, `CustomerDetails.City` | 1 to 100 characters |
| `Orders.Pincode`, `CustomerDetails.Pincode` | six digits, the first not 0 |
| `Orders.Phone`, `CustomerDetails.Phone` | ten digits, the first 6 to 9 |
| `Payments.Token` | `tok_` then lower-case letters or `_`, at most 100 characters |
| `BasketLines.Quantity` | 1 to 20 |

A message is refused, and set aside at once, if a required value is missing, an id is empty, an amount
or price is not above zero, a version is below 1 or a text is longer than its column.

## Catalog (`methi_catalog`)

`Restaurants` and `MenuItems` gain `Version` (number, starts at 1, raised on every change, and used to
refuse two changes at once). New table: `OutboxMessages`.

## Ordering (`methi_ordering`)

| Table                  | Fields                                                                                             |
| ---------------------- | -------------------------------------------------------------------------------------------------- |
| `CopiedRestaurants`    | `Id`, `Version`, `Name`, `AddressLine`, `City`, `Pincode`, `IsActive`                              |
| `CopiedOpeningPeriods` | `Id`, `RestaurantId`, `Day`, `OpensAt`, `ClosesAt`                                                 |
| `CopiedMenuItems`      | `Id`, `RestaurantId`, `Version`, `Name`, `Price`, `IsAvailable`, `IsActive`                        |
| `Baskets`              | `CustomerId` (key), `RestaurantId`, `UpdatedAt`, `RowVersion`                                      |
| `BasketLines`          | `CustomerId` + `ItemId` (key), `Quantity` (1 to 20), `AddedAt`                                     |
| `CustomerDetails`      | `CustomerId` (key), `AddressLine`, `City`, `Pincode`, `Phone`                                      |
| `Orders`               | `Id`, `CustomerId`, `RestaurantId`, `RestaurantName`, `Status`, `CancellationReason`, `Total`, `AddressLine`, `City`, `Pincode`, `Phone`, `PlacedAt`, `DeadlineAt`, `PaymentReleasedAt`, `IdempotencyKey`, `RequestHash`, `RowVersion` |
| `OrderLines`           | `OrderId` + `ItemId` (key), `Name`, `UnitPrice`, `Quantity`                                        |

Unique: `Orders(CustomerId, IdempotencyKey)`. Indexes: `Orders(CustomerId, PlacedAt)`,
`Orders(Status, DeadlineAt)`, `CopiedMenuItems(RestaurantId)`.

`CustomerId` is the `sub` of the access token. A basket holds at most 50 items in total.

A copied restaurant is open by the same rule as in Catalog: India time, the opening time included, the
closing time not, and a closing time not later than the opening time falls on the next day.

### Order states

```mermaid
stateDiagram-v2
  [*] --> PendingPayment: checkout accepted
  PendingPayment --> AwaitingRestaurant: PaymentAuthorised
  PendingPayment --> Cancelled: PaymentDeclined, or 5 minutes pass
  AwaitingRestaurant --> Cancelled: 8 minutes pass
  Cancelled --> [*]
```

| Event, by state            | `PendingPayment`                     | `AwaitingRestaurant`       | `Cancelled`           |
| -------------------------- | ------------------------------------ | -------------------------- | --------------------- |
| `PaymentAuthorised`        | move on, publish                     | ignore                     | send `VoidPayment`    |
| `PaymentDeclined`          | cancel, restore basket, publish      | ignore                     | ignore                |
| `PaymentVoided`            | ignore                               | ignore                     | record release        |
| time limit passed          | cancel, void, restore basket, publish | cancel, void, publish     | nothing               |

Cancellation reasons: `PaymentDeclined`, `PaymentTimedOut`, `RestaurantDidNotRespond`. The basket is
restored only if the customer has none.

## Payment (`methi_payment`)

| Table                    | Fields                                                                                        |
| ------------------------ | --------------------------------------------------------------------------------------------- |
| `Payments`               | `OrderId` (key), `Amount`, `Token`, `Status`, `VoidRequested`, `Attempted`, `VoidAttempts`, `ExpiresAt`, `NextAttemptAt`, `NeedsAttention`, `RowVersion` |
| `ProviderAuthorisations` | `IdempotencyKey` (key), `Amount`, `Status` — the mock provider's own memory                   |

### Payment states

```mermaid
stateDiagram-v2
  [*] --> Pending: AuthorisePayment
  [*] --> NotCharged: VoidPayment arrives first
  Pending --> Authorised: approved
  Pending --> Declined: declined
  Pending --> NotCharged: cancelled or expired, and the provider has nothing
  Authorised --> Voided: release requested
```

`NextAttemptAt` is set while the worker has something to do, and empty otherwise. A release that fails
10 times sets `NeedsAttention`.
