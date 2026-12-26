# Feature Specification: Restaurant Order Handling

**Feature Branch**: `claude/ecstatic-lamport-q7t3ja`

**Created**: 2026-12-26

**Status**: Draft

**Input**: User description: "Restaurant order API, spec 006. Use specs/006-restaurant-orders/brief.md as the input." The brief: restaurant staff accept or reject paid orders, the money is taken on acceptance, and food is marked ready. Backend and contracts first; staff screens come later.

## Clarifications

### Session 2026-12-26

- Q: If staff send the same answer again for an order, should the repeat succeed? → A: Yes. It returns the order's current state and does nothing more; a different answer is still refused.
- Q: Must staff give a reason when rejecting an order? → A: No. The order shows that the restaurant declined it.
- Q: Can one staff member work at more than one restaurant? → A: No. One restaurant per person; a restaurant can have several staff.
- Q: How should an administrator identify the person to add as staff? → A: By their account identifier from the sign-in system, with a name to show.

## User Scenarios & Testing _(mandatory)_

Restaurant staff and administrators use the system's interface directly in this feature, without
screens. Customers use the order pages they already have.

### User Story 1 - Accept a waiting order (Priority: P1)

A staff member sees the orders waiting for their restaurant and accepts one. The customer's money is
taken, and preparation starts only once it has been.

**Why this priority**: Today every paid order is cancelled because nothing can accept it. This is the
smallest change that lets an order move forward.

**Independent Test**: With a staff member linked to a restaurant and a paid order waiting, list the
orders, accept one, and see it move to preparing with the money taken exactly once.

**Acceptance Scenarios**:

1. **Given** an order waiting for the staff member's restaurant, **When** they list their orders, **Then** it is listed with its items, quantities, total, the time it was placed and the time it must be answered by
2. **Given** a waiting order, **When** staff accept it, **Then** it shows as taking payment, and once the money is taken it shows as preparing
3. **Given** an accepted order, **When** the 8-minute answer limit passes, **Then** the order is not cancelled
4. **Given** an accepted order, **When** the customer views it, **Then** they see its current state

---

### User Story 2 - Reject a waiting order (Priority: P1)

A staff member turns down an order the restaurant cannot make. The customer is not charged.

**Why this priority**: A restaurant that cannot refuse would have to take money for food it will not
make, or let the customer wait out the time limit.

**Independent Test**: Reject a waiting order and see it cancelled, the money hold released and the
customer told the restaurant declined it.

**Acceptance Scenarios**:

1. **Given** a waiting order, **When** staff reject it, **Then** it is cancelled, the money hold is released and no money is taken
2. **Given** a rejected order, **When** the customer views it, **Then** they see that the restaurant declined it and, once confirmed, that the payment was released
3. **Given** an order that is no longer waiting, **When** staff send an answer it has not already had, **Then** it is refused and the current state is given
4. **Given** an order already accepted or rejected by staff, **When** the same answer is sent again, **Then** it succeeds, returns the current state and changes nothing

---

### User Story 3 - Link staff to a restaurant (Priority: P2)

An administrator says which people work at which restaurant, and removes them when they leave.

**Why this priority**: Stories 1 and 2 need a link to exist. They can be tried with a prepared link,
so managing links comes next.

**Independent Test**: Add a staff member and see them reach that restaurant's orders; remove them and
see them refused.

**Acceptance Scenarios**:

1. **Given** an active restaurant, **When** an administrator adds a person as its staff, **Then** that person can list its orders
2. **Given** a linked staff member, **When** an administrator removes them, **Then** they can no longer see or answer its orders
3. **Given** a person linked to one restaurant, **When** an administrator adds them to another, **Then** it is refused
4. **Given** someone who is not an administrator, **When** they try to add, list or remove staff, **Then** they are refused

---

### User Story 4 - Mark food ready (Priority: P2)

A staff member marks an order ready once the food is prepared.

**Why this priority**: It completes the restaurant's part and is what delivery will later start from.

**Independent Test**: Mark a preparing order ready and see the state change for staff and customer.

**Acceptance Scenarios**:

1. **Given** a preparing order, **When** staff mark it ready, **Then** it shows as ready
2. **Given** an order that is neither preparing nor ready, **When** staff mark it ready, **Then** it is refused and the current state is given

---

### User Story 5 - Payment that fails or goes unanswered (Priority: P3)

Taking the money can fail, or the payment provider can stay silent. The order must never be cooked
unpaid or charged twice.

**Why this priority**: It happens rarely, but getting it wrong costs money.

**Independent Test**: Use test payment methods that fail and that answer late when the money is
taken, and check the order's state and what was charged.

**Acceptance Scenarios**:

1. **Given** an accepted order, **When** taking the money fails, **Then** the order is cancelled, any hold is released, nothing is prepared and the customer's basket is restored
2. **Given** an accepted order, **When** the result is unknown, **Then** the order stays taking payment while the system checks, and the money is taken at most once
3. **Given** an order still taking payment 5 minutes after acceptance, **When** the limit passes, **Then** an alert is raised for an administrator and the order is not cancelled
4. **Given** that alert, **When** the result arrives later, **Then** the order moves to preparing or cancelled accordingly

---

### Edge Cases

- A staff member accepts at the moment the answer limit passes: either the acceptance or the cancellation happens, never both
- Two staff answer the same order at once, one accepting and one rejecting: one succeeds and the other is told the order has changed
- The same answer is sent twice, or ready is marked twice: the second succeeds with the current state, and nothing is charged or announced again
- An order was already waiting when the staff member was added: they can see and answer it
- A person has the staff role but no restaurant link: every staff request is refused
- A restaurant is made inactive with orders in progress: its staff can still finish them
- A removed staff member is added again, to the same restaurant or another: the new link applies
- A part of the system is down when staff are added, removed or answer an order: the change takes effect once it is back
- A customer starts a new basket before a payment failure restores the old one: the new basket is kept

## Requirements _(mandatory)_

### Functional Requirements

**Staff links**

- **FR-001**: Administrators MUST be able to add, list and remove the staff of a restaurant, identifying each person by their account identifier and a name
- **FR-002**: A person MUST be linked to at most one restaurant at a time; a restaurant MAY have several staff
- **FR-003**: Removing a link MUST mark it inactive instead of deleting it, and rebuilding the system's copies of restaurant data MUST include staff links, removed ones too
- **FR-004**: A person MUST be able to use staff requests only when they have the restaurant staff role and an active link

**Seeing orders**

- **FR-005**: Staff MUST be able to list and view the orders of their own restaurant that have reached it, and filter them by state; waiting orders MUST come oldest first
- **FR-006**: Staff MUST see each order's items, quantities, prices, total, state, the time placed and, while waiting, the time to answer by, and MUST NOT see the customer's address, phone number or payment details
- **FR-007**: Staff requests about another restaurant's order MUST be refused without saying whether it exists

**Answering and preparing**

- **FR-008**: Staff MUST be able to accept or reject an order only while it is waiting for the restaurant; repeating an answer the order has already had from staff, including marking it ready, MUST succeed with the current state and change nothing
- **FR-009**: The existing 8-minute answer limit MUST stay: an unanswered order is cancelled and its money hold released
- **FR-010**: Rejecting MUST need no reason from staff, MUST cancel the order as declined by the restaurant, release the money hold and leave the basket as it is
- **FR-011**: Accepting MUST start taking the held money, and preparation MUST NOT start before it is taken
- **FR-012**: The money for an order MUST be taken at most once, however often it is asked for or answered
- **FR-013**: A failure to take the money MUST cancel the order, release any hold and restore the customer's basket if they have no other
- **FR-014**: An unknown result MUST be followed up until it is known; after 5 minutes an alert MUST be raised for an administrator, as an error record and a count that monitoring can watch
- **FR-015**: Staff MUST be able to mark a preparing order ready
- **FR-016**: Of answers that arrive together, or together with a time limit, exactly one MUST take effect; those giving a different answer MUST be told the order has changed
- **FR-017**: Late, repeated or out-of-order internal notices MUST NOT change a cancelled order or move any order backwards

**Telling others**

- **FR-018**: The system MUST announce that an order is confirmed and that it is ready, so that delivery and notifications can use it later
- **FR-019**: The customer's order list and order page MUST show taking payment, preparing, ready and the new cancellation reasons in plain words

**Contracts and operation**

- **FR-020**: New requests and internal messages MUST be described in the published contracts before they are built, with version changes where existing ones change
- **FR-021**: Staff actions, staff link changes and payment results MUST be recorded and measurable, without customer contact details or payment references

### Key Entities

- **Staff link**: which person works at which restaurant, their name, and whether the link is active
- **Order**: gains the states taking payment, preparing and ready, and the cancellation reasons restaurant declined and payment could not be taken
- **Payment**: the money for one order; gains taken and failed-to-take results

## Out of Scope

- Reminders to a silent restaurant, email, pushed live updates and telling restaurants about new orders
- Staff screens, and staff editing their menu, prices or opening hours
- Cancellation by a customer or administrator, a restaurant giving up on an accepted order, and refunds
- Payment provider webhooks and scheduled reconciliation
- Delivery and drivers
- Granting the restaurant staff role, and creating accounts
- Administrator screens or lists for alerts

## Success Criteria _(mandatory)_

### Measurable Outcomes

- **SC-001**: A staff member can take an order from waiting to ready without any step outside this feature
- **SC-002**: On the local environment with everything running, 95% of accepted orders with a working payment method are preparing within 5 seconds
- **SC-003**: In 100% of test runs, no order is preparing or ready without its money taken, no order's money is taken twice, and no rejected order is charged
- **SC-004**: 100% of attempts to read or answer another restaurant's orders are refused
- **SC-005**: Adding or removing staff takes effect within 10 seconds when all parts are running
- **SC-006**: After any one part is stopped and restarted, every answer given is kept, and no order stays taking payment for more than 1 minute once the payment provider can be reached
- **SC-007**: The changed order pages have no violations in the automated accessibility checks
- **SC-008**: Browsing, sign-in, ordering and city features pass their existing tests with unchanged behaviour

## Assumptions

- **Approved design**: `docs/architecture/target-architecture.md`, flows 03 and 06 and ADR-001, 003, 004 and 005 apply. If they conflict with this spec, the design wins.
- **Staff accounts**: the account and its restaurant staff role already exist; an administrator knows the account identifier.
- **Ready orders**: they stay ready until delivery is built.
- **Payment**: the pretend payment provider is extended to take money, to fail and to answer late.
- **Announcements**: until delivery exists, who receives the confirmed and ready announcements is decided in planning.
