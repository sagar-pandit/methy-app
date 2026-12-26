# Data Model: Restaurant Order Handling

## Catalog: `Staff` (new)

| Field | Type | Rules |
|---|---|---|
| `UserId` | text | key; required, at most 100 |
| `RestaurantId` | id | required; an active restaurant when added |
| `Name` | text | required, 1 to 100 after trimming |
| `IsActive` | bool | false once removed |
| `Version` | int | starts at 1, raised on every change |
| `RowVersion` | rowversion | concurrent admin changes: one wins, the other gets 409 |

Adding: new row, or reactivate an inactive one. An active link elsewhere or here is 409.

## Ordering: `StaffCopy` (new)

`UserId` (key, at most 100), `RestaurantId`, `IsActive`, `Version`. An older version is ignored; the
same version is applied again. No name is copied.

## Ordering: `Orders` (changed)

| Field | Type | Rules |
|---|---|---|
| `Status` | text | adds `Capturing`, `Preparing`, `Ready` |
| `CancellationReason` | text | adds `RestaurantRejected`, `PaymentCaptureFailed` |
| `ReachedRestaurantAt` | time, optional | set when the money is held |
| `AcceptedAt` | time, optional | set on accept |
| `ReadyAt` | time, optional | set on mark ready |

Index on (`RestaurantId`, `Status`, `ReachedRestaurantAt`).

| From | Event | To | `DeadlineAt` |
|---|---|---|---|
| `AwaitingRestaurant` | accept | `Capturing` | now + 5 min |
| `AwaitingRestaurant` | reject | `Cancelled` (`RestaurantRejected`), void | cleared |
| `AwaitingRestaurant` | 8 minutes pass | `Cancelled`, void (as today) | cleared |
| `Capturing` | `PaymentCaptured` | `Preparing`, publish `OrderConfirmed` | cleared |
| `Capturing` | `CaptureFailed` | `Cancelled` (`PaymentCaptureFailed`), void | cleared |
| `Capturing` | 5 minutes pass | unchanged, alert once | cleared |
| `Preparing` | mark ready | `Ready`, publish `OrderReady` | none |

Any other combination changes nothing.

## Payment: `Payments` (changed)

| Field | Type | Rules |
|---|---|---|
| `Status` | text | adds `Captured` |
| `CaptureRequested` | bool | set by `CapturePayment` |
| `CaptureAttempted` | bool | the provider may already have captured |
| `CaptureRefused` | bool | refused for good; only a release can follow |

`ProviderStatus` adds `Captured` and `CaptureRefused`. `CapturePayment` for a payment that is
missing or holds nothing publishes `CaptureFailed`; for a captured one it publishes
`PaymentCaptured` again.
