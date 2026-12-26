# Flows

Flowcharts for the [target design](../target-architecture.md). Flows 01 (sign in), 02 (browse
restaurants), 04 (reliable messaging) and 05 (checkout and authorisation) are built, and so is
03 without Notification's staff copy; the rest are not, except where a flow says so. The message names that exist are fixed in the
[AsyncAPI contract](../../../api/messaging.asyncapi.yml); the others are proposals. Time limits are in [Deadlines](../target-architecture.md#deadlines).

| Flow                                                                       | Priority  | What goes wrong if it is wrong     |
| -------------------------------------------------------------------------- | --------- | ---------------------------------- |
| [01 Sign in and authorised request](01-sign-in.md)                         | Critical  | People see or change others' data  |
| [04 Reliable messaging](04-reliable-messaging.md)                          | Critical  | Orders get lost or processed twice |
| [05 Checkout and authorisation](05-checkout-and-authorisation.md)          | Critical  | Double orders or wrong prices      |
| [06 Restaurant, capture and kitchen](06-restaurant-capture-and-kitchen.md) | Critical  | Food cooked without payment        |
| [07 Cancel and refund](07-cancel-and-refund.md)                            | Critical  | Customers are not refunded         |
| [09 Webhook and reconciliation](09-payment-webhook-and-reconciliation.md)  | Critical  | Charges nobody knows about         |
| [08 Delivery](08-delivery.md)                                              | Important | Orders stuck with no driver        |
| [03 Menu and staff changes](03-menu-and-staff-changes.md)                  | Important | Old prices, or old staff access    |
| [10 Live updates and location](10-live-updates-and-location.md)            | Important | Stale or leaked live data          |
| [02 Browse restaurants](02-browse-restaurants.md)                          | Simple    | Built first to prove the path      |

Not drawn: cart editing, profile screens, menu forms, email content and reports. They carry no
cross-service risk.
