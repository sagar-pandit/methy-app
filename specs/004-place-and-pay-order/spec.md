# Feature Specification: Place and Pay for an Order

**Feature Branch**: `feature/004-place-and-pay-order`

**Created**: 2026-12-26

**Status**: Draft

**Input**: User description: "Place and pay for an order: the first slice of build step 3 in docs/architecture/target-architecture.md. A signed-in customer builds a basket from a restaurant's menu, checks out with delivery address and contact details, and pays through a mock payment provider (authorisation only). The order ends as awaiting the restaurant or cancelled (declined payment or payment deadline passed, with void if money may be held). Checkout is rejected if the restaurant is closed, an item is unavailable or a price changed, and repeating a checkout never creates a second order. Follows docs/architecture/flows 04 (reliable messaging), 05 (checkout and authorisation) and the menu part of 03 (Ordering's copy of menus and prices), and ADR-001, 003, 004 and 005. Later specs cover restaurant accept and reject, capture, kitchen, customer and admin cancel, refunds, payment webhooks and reconciliation."

## User Scenarios & Testing _(mandatory)_

### User Story 1 - Build a basket (Priority: P1)

A signed-in customer picks dishes from a restaurant's menu, changes quantities and sees the total.

**Why this priority**: Nothing can be ordered without a basket. It is the first step of every order.

**Independent Test**: Sign in as a customer, add, change and remove items on a restaurant's menu, then sign in again in another browser and check the basket is the same.

**Acceptance Scenarios**:

1. **Given** a signed-in customer on a restaurant's menu, **When** they add an available item, **Then** the basket shows the restaurant, the item, its quantity, its price and the total
2. **Given** an item in the basket, **When** the customer changes its quantity or removes it, **Then** the total updates
3. **Given** a basket, **When** the customer leaves and signs in later or on another device, **Then** the basket is still there
4. **Given** a basket from one restaurant, **When** the customer adds an item from another, **Then** they are asked whether to replace the basket, and nothing changes unless they agree
5. **Given** a visitor who is not signed in, **When** they try to add an item, **Then** they are asked to sign in and return to the same menu afterwards
6. **Given** an unavailable item, **When** the customer looks at it, **Then** it cannot be added

---

### User Story 2 - Check out and pay (Priority: P2)

The customer gives a delivery address and contact number, chooses a test payment method and places the order. They then follow it until the payment is approved and the order is waiting for the restaurant.

**Why this priority**: This is the point of the feature: a paid order that the restaurant can act on.

**Independent Test**: With a filled basket, check out with a payment method that approves, and check the order reaches "Waiting for restaurant" with the right items, prices, address and total.

**Acceptance Scenarios**:

1. **Given** a filled basket from an open restaurant, **When** the customer places the order, **Then** they are told at once that the order is received and waiting for payment
2. **Given** a received order, **When** the payment is approved, **Then** its status becomes "Waiting for restaurant" without the customer doing anything
3. **Given** an order has been placed, **When** the customer looks at their basket, **Then** it is empty
4. **Given** a customer who has ordered before, **When** they check out again, **Then** their last delivery address and contact number are filled in and can be changed
5. **Given** missing or invalid delivery details, **When** the customer places the order, **Then** nothing is ordered and each problem is named next to its field
6. **Given** a customer with orders, **When** they open their orders, **Then** they see each order with its restaurant, total, time and status, newest first, and can open one for its details
7. **Given** a placed order, **When** menu prices change afterwards, **Then** the order still shows the prices the customer agreed to

---

### User Story 3 - Never pay a wrong price or order twice (Priority: P3)

The customer is stopped before paying if the restaurant has closed, a dish has sold out or a price has changed, and repeated or retried checkouts give one order.

**Why this priority**: The happy path works without it, but money is involved: a surprise price or a double order destroys trust.

**Independent Test**: Fill a basket, then change a price, mark an item unavailable or check out outside opening hours, and check the order is refused with the reason. Send one checkout many times and check there is one order and one payment.

**Acceptance Scenarios**:

1. **Given** a price has changed since the customer saw it, **When** they place the order, **Then** it is refused, the old and new prices are shown, and they can confirm the new total and order again
2. **Given** an item in the basket is no longer available, **When** they place the order, **Then** it is refused and they are told which item to remove
3. **Given** the restaurant is closed or no longer exists, **When** they place the order, **Then** it is refused with that reason and the basket is kept
4. **Given** a customer selects "Place order" twice, or retries after losing the connection, **When** both requests arrive, **Then** there is one order and one payment, and both answers refer to it
5. **Given** an order was already placed with a checkout, **When** the same checkout is sent again with different contents, **Then** it is rejected and no order is created
6. **Given** an administrator, **When** they change an item's price or availability or a restaurant's opening hours, **Then** browsing shows the change and checkout enforces it
7. **Given** anyone who is not an administrator, **When** they try to change menu data, **Then** they are refused and nothing changes

---

### User Story 4 - A payment that fails or goes unanswered ends cleanly (Priority: P4)

When payment is declined, takes too long or gets no answer, or the restaurant never responds, the order is cancelled and no money stays held. The customer can see why.

**Why this priority**: These cases decide whether customers lose money. Each waiting state needs a way out.

**Independent Test**: Order with test payment methods that decline, answer late and never answer, and move the clock past each time limit. Check the status, the reason shown and that no money is held.

**Acceptance Scenarios**:

1. **Given** a payment method that declines, **When** the customer places the order, **Then** the order is cancelled, the reason says the payment was declined, no money is held, and the items are back in the basket
2. **Given** an order waiting for payment, **When** 5 minutes pass without a result, **Then** it is cancelled
3. **Given** an order was cancelled while its payment result was unknown, **When** the payment is later found to be approved, **Then** the held money is released and the order stays cancelled
4. **Given** the payment provider does not answer in time, **When** the system tries again, **Then** the customer is charged at most once
5. **Given** an order waiting for the restaurant, **When** 8 minutes pass without a response, **Then** it is cancelled, the held money is released and the customer can see why
6. **Given** a customer who has started a new basket, **When** an earlier order's payment is declined, **Then** the new basket is not changed

---

### User Story 5 - Orders survive failures (Priority: P5)

If a part of the system stops while orders are being processed, orders are completed or cancelled once it returns. None are lost or paid twice.

**Why this priority**: It only matters when something breaks, but it is the main thing this step teaches, and money depends on it.

**Independent Test**: Stop each part in turn (message delivery, payment, ordering), place orders, restart it and check every order. Deliver the same internal message twice and out of order.

**Acceptance Scenarios**:

1. **Given** message delivery between parts of Methy is down, **When** a customer places an order, **Then** it is still accepted, and it is processed after delivery returns
2. **Given** the payment part is down, **When** it returns within the time limit, **Then** waiting orders are paid and move on
3. **Given** the same message arrives twice or late, **When** it is handled, **Then** nothing happens a second time and no order moves backwards
4. **Given** a message keeps failing, **When** the retries run out, **Then** it is set aside with enough detail to find and fix it, and other orders carry on

---

### Edge Cases

- **Cancelled before payment was attempted**: the payment is never requested from the provider afterwards.
- **Approval arrives just as the time limit passes**: exactly one outcome wins. If the order is cancelled, the money is released.
- **Releasing held money fails**: it is retried, and if it still fails it is recorded for an administrator.
- **Restaurant closes between adding items and checking out**: checkout is refused.
- **Restaurant closes after the order is placed**: the order is not affected.
- **Menu not yet known to Ordering** (new data, or a delayed update): checkout is refused with "try again shortly", never accepted unchecked.
- **Basket holds an item that was removed**: it is shown as no longer on the menu and must be removed before checkout.
- **Empty basket**: checkout is not offered and is refused if requested.
- **Session ends during checkout**: the customer signs in again and finds the basket unchanged.
- **Closed restaurant**: items can be added, the basket says it is closed, and checkout is refused.
- **Same account in two tabs**: a checkout made from an out-of-date view of the basket is refused, and the current basket is shown.

## Clarifications

### Session 2026-12-26

- Q: How should menus be changed in this feature? → A: Administrator-only requests to change price, availability and opening hours, with no screens
- Q: What happens to the basket when a payment is declined or times out? → A: The items are put back into the basket, unless the customer has started a new one
- Q: Can a customer have more than one order in progress? → A: Yes, there is no limit
- Q: Can items be added to the basket while the restaurant is closed? → A: Yes; only checkout is refused
- Q: How is a long list of orders shown? → A: In pages of 20, newest first
- Q: What happens to a message that is set aside after its retries? → A: It is kept, logged and counted, and replayed by hand; there is no screen

## Requirements _(mandatory)_

### Functional Requirements

**Basket**

- **FR-001**: Only users with the customer role MUST be able to have a basket and order
- **FR-002**: Each customer MUST have one basket, holding items from one restaurant, kept between visits and devices
- **FR-003**: Customers MUST be able to add, remove and change quantities, from 1 to 20 of an item and at most 50 items in total
- **FR-004**: The basket total MUST be the sum of item prices in Indian rupees, with no tax, fees or discounts
- **FR-005**: Replacing a basket with another restaurant's items MUST need the customer's confirmation
- **FR-005a**: Items MUST be addable while the restaurant is closed, with the closed status shown in the basket
- **FR-005b**: When an order is cancelled because its payment was declined or timed out, its items MUST be put back into the basket if the basket is empty

**Checkout**

- **FR-006**: Checkout MUST require a delivery address (address line, city, six-digit PIN code) and a contact phone number (10-digit Indian mobile number), and MUST remember the last ones used
- **FR-007**: Checkout MUST refuse the order, saying why, if the restaurant is closed or inactive, an item is unavailable or removed, or a price differs from the one the customer was shown
- **FR-008**: Ordering MUST check and charge using its own copy of menus, prices, opening hours and restaurant address
- **FR-009**: One checkout MUST create at most one order, however often or concurrently it is sent; reuse of the same checkout with different contents MUST be rejected
- **FR-009a**: A customer MAY have any number of orders in progress
- **FR-010**: An accepted checkout MUST be acknowledged without waiting for the payment result
- **FR-011**: An order MUST keep the item names, prices, total, address and contact number as they were when it was placed

**Payment**

- **FR-012**: Payment MUST only hold (authorise) the money. Nothing is taken in this feature
- **FR-013**: The mock payment provider MUST offer repeatable test methods that approve, decline, answer late and never answer
- **FR-014**: Methy MUST NOT ask for, receive or store card numbers. The payment reference from the provider MUST be passed only to the payment part and MUST NOT appear in logs
- **FR-015**: A provider call with no answer MUST be treated as unknown, not failed, and retried or checked in a way that cannot hold money twice
- **FR-016**: Held money for a cancelled order MUST be released, including when the approval arrives after the cancellation

**Order status and time limits**

- **FR-017**: An order MUST be in one of: waiting for payment, waiting for restaurant, or cancelled. A cancelled order MUST NOT change again
- **FR-018**: An order waiting for payment MUST be cancelled after 5 minutes, and one waiting for the restaurant after 8 minutes. Both limits MUST be configurable
- **FR-019**: Customers MUST be able to list their orders, newest first in pages of 20, and open one, showing items, total, address, status and, if cancelled, the reason
- **FR-020**: An open order view MUST show a status change within 5 seconds without a manual reload
- **FR-021**: A customer MUST NOT be able to see or change another customer's basket, details or orders

**Menu copy**

- **FR-022**: Changes to menu items, prices, availability, opening hours, address and active status MUST reach Ordering's copy. An older change MUST NOT overwrite a newer one, and removals MUST be marked inactive, not deleted
- **FR-023**: It MUST be possible to rebuild Ordering's copy completely from Catalog
- **FR-024**: Administrators MUST be able to change a menu item's price and availability and a restaurant's opening hours while the system runs, and to start a rebuild of the copy. These are requests without screens, and MUST be refused for anyone else

**Reliability and quality**

- **FR-025**: An accepted order, and every step that follows it, MUST NOT be lost when any one part of Methy stops and restarts
- **FR-026**: Handling a repeated, late or early message MUST NOT repeat an action or move an order backwards. Early messages MUST be kept and tried again
- **FR-027**: A message that keeps failing MUST be set aside without blocking others, kept until handled, logged and counted, and able to be replayed by hand
- **FR-028**: All input MUST be validated, and errors MUST NOT reveal internal details
- **FR-029**: Every order MUST be traceable from the customer's request through all the parts that handled it, without recording personal or payment data
- **FR-030**: The new pages and states MUST be usable by keyboard and screen reader and pass the project's automated accessibility checks

### Key Entities

- **Basket**: One customer's chosen items from one restaurant, with quantities. Prices come from the menu copy.
- **Delivery details**: A customer's last used address and contact phone number.
- **Order**: A placed basket. Has a customer, restaurant, copied items and prices, total, delivery details, status, cancellation reason and time limit.
- **Payment**: The money held for one order, with its state (waiting, held, declined, released, not charged) and amount.
- **Menu copy**: Ordering's versioned copy of each restaurant's address, opening hours, items, prices and availability.

### Out of Scope

- Restaurant accepting or rejecting, taking the money (capture), preparation and ready status
- Customer or admin cancellation, and refunds
- Payment provider webhooks and scheduled reconciliation
- Telling the restaurant about new orders, reminders, email and pushed live updates
- Delivery, drivers and delivery areas or fees
- An address book with several saved addresses
- Linking staff to restaurants and copying staff records
- Administrator screens for failed payments or set-aside messages
- Real payment providers, tax, promotions
- Menu editing screens, editing by restaurant staff, and adding restaurants or dishes

## Success Criteria _(mandatory)_

### Measurable Outcomes

- **SC-001**: A signed-in customer can go from a restaurant's menu to a placed order in under 2 minutes
- **SC-002**: On the local environment with everything running, 95% of orders with an approving payment method are waiting for the restaurant within 5 seconds
- **SC-003**: Sending one checkout many times, also at the same moment, gives exactly one order and one money hold in 100% of test runs
- **SC-004**: No cancelled order has money held once the provider has given its answer and been reachable for 1 minute
- **SC-005**: After any one part is stopped and restarted during checkouts, 100% of accepted orders are present, none is paid twice, and none is past its time limit 1 minute later
- **SC-006**: A price or availability change is enforced at checkout within 10 seconds when all parts are running
- **SC-007**: 100% of attempts to read or change another customer's basket or order are refused
- **SC-008**: The new pages and states have no violations in the automated accessibility checks
- **SC-009**: Browsing and sign-in pass all their existing tests unchanged in behaviour

## Assumptions

- **Approved design**: `docs/architecture/target-architecture.md`, flows 03 to 05 and ADR-001, 003, 004 and 005 apply. If they conflict with this spec, the design wins.
- **Restaurant time limit**: the design's 8-minute limit is included, although accepting comes later, so that no order waits for ever. Until then, **every paid order is cancelled after 8 minutes**. The 90-second reminder comes with the restaurant screens.
- **Test payment methods**: the customer chooses one by name at checkout; there is no card form.
- **Basket limits and phone format**: 20 per item, 50 in total and an Indian mobile number are our own choices.
- **Other menu data**: a change of address or active status comes from reloading the sample data and rebuilding the copy.
- **Currency and time**: Indian rupees and India time, as in `002-browse-restaurants`.
- **Messages with no reader yet**: order events meant for notification and delivery are published and expire after 24 hours unread; no behaviour depends on them.
- **Load**: the target load is proven in build step 5, not here.
- **Existing features**: this builds on `002-browse-restaurants` and `003-sign-in`, including accounts, roles and request protection.
