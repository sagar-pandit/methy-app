# Feature Specification: Cities

**Feature Branch**: `claude/ecstatic-lamport-q7t3ja`

**Created**: 2026-12-26

**Status**: Draft

**Input**: User description: "Add cities to Methi, API first (backend and contracts; screens in a later spec). Every restaurant belongs to a city, and visitors browse restaurants for a chosen city. The only country for now is India, so no country selection. Follow docs/architecture/target-architecture.md and the existing 002-browse-restaurants and 004-place-and-pay-order behaviour."

## Clarifications

### Session 2026-12-26

- Q: What happens when the delivery city differs from the restaurant's city? → A: Checkout is rejected
- Q: How is the list of cities managed? → A: Administrators can add cities
- Q: Is a city required to list restaurants? → A: Yes, in a new version of the list. The current version stays unchanged, so the current app keeps working
- Q: Should the current checkout page explain a city rejection in this feature? → A: Yes, only that message. The city picker and other screens come later
- Q: Should checkout accept other spellings of a city, such as "Bangalore" for "Bengaluru"? → A: Yes. A city can have alternative names, which administrators set when adding it

## User Scenarios & Testing _(mandatory)_

Because this feature adds no screens (only one message on the current checkout page), "visitor", "customer" and "administrator" mean someone using the published interface in that role.

### User Story 1 - Browse the restaurants of a city (Priority: P1)

A visitor sees which cities Methi serves, picks one and sees only that city's restaurants.

**Why this priority**: This is the point of the feature. A visitor can only order from a nearby restaurant.

**Independent Test**: With the sample data, request the cities, then the restaurants of each, and check every active restaurant appears in exactly its own city.

**Acceptance Scenarios**:

1. **Given** the sample data, **When** a visitor who is not signed in asks for the cities, **Then** they get the active cities sorted by name
2. **Given** a city with restaurants, **When** the visitor lists its restaurants, **Then** they get only that city's active restaurants, paged, open ones first, then by name
3. **Given** an active city without restaurants, **When** the visitor lists it, **Then** they get an empty result, not an error
4. **Given** a request without a city, **When** it is made to the new list, **Then** it is rejected as invalid and names the missing value
5. **Given** a city that does not exist or is inactive, **When** the visitor lists it, **Then** they are told it was not found
6. **Given** the current app, **When** it lists restaurants as before, **Then** it behaves as it did before this feature

---

### User Story 2 - Deliver only within the restaurant's city (Priority: P2)

A customer cannot place an order to be delivered in a different city from the restaurant.

**Why this priority**: It stops orders that could never be delivered, before any money is held.

**Independent Test**: Check out the same basket with a matching and then a different delivery city.

**Acceptance Scenarios**:

1. **Given** a basket from a restaurant in Pune, **When** the customer checks out with a delivery address in Mumbai, **Then** checkout is rejected with that reason, no order is created, no money is held and the basket is unchanged
2. **Given** the same basket, **When** the delivery city is "pune" with extra spaces around it, **Then** the city is accepted
3. **Given** the current checkout page, **When** checkout is rejected for the city, **Then** it names the city the restaurant delivers in, and the customer can correct the city and place the order
4. **Given** orders placed before this feature, **When** the customer views them, **Then** they are unchanged
5. **Given** a basket from a restaurant in Bengaluru, **When** the delivery city is "Bangalore", **Then** the city is accepted and the order keeps what the customer typed

---

### User Story 3 - Manage cities (Priority: P3)

An administrator adds a new city and can turn a city off or on.

**Why this priority**: The sample cities are enough to use the first two stories.

**Independent Test**: Add a city, see it in the city list, deactivate it and see it gone.

**Acceptance Scenarios**:

1. **Given** an administrator, **When** they add a city with a new name, **Then** it appears in the city list
2. **Given** a city called "Pune", **When** an administrator adds "pune", **Then** it is rejected as already existing
3. **Given** a city with active restaurants, **When** an administrator deactivates it, **Then** it is rejected and nothing changes
4. **Given** a city without active restaurants, **When** an administrator deactivates it, **Then** it leaves the city list, and reactivating it brings it back
5. **Given** an administrator, **When** they add a city with an alternative name already used by another city, **Then** it is rejected and nothing is created
6. **Given** someone who is not an administrator, **When** they try to add or change a city, **Then** they are refused

### Edge Cases

- **Two administrators add the same city at once**: only one city is created.
- **Blank or overlong city name**: rejected, naming the invalid value. The limit is 100 characters.
- **Unknown spellings**: a spelling that is not the city's name or one of its alternative names, such as a typing mistake, is rejected at checkout.
- **Deactivating an already inactive city, or activating an active one**: succeeds and changes nothing.
- **Repeated checkout**: repeating an accepted checkout still returns the same order.
- **Page beyond the end of a city's list**: an empty result, as in 002.

## Requirements _(mandatory)_

### Functional Requirements

**Cities and browsing**

- **FR-001**: Every restaurant MUST belong to exactly one city
- **FR-002**: Visitors MUST be able to list the active cities, sorted by name, without signing in
- **FR-003**: A new version of the restaurant list MUST require a city and return only that city's active restaurants, with the paging, ordering, open status and request limits of 002
- **FR-004**: That list MUST reject a missing or malformed city reference as invalid, and report an unknown or inactive city as not found
- **FR-005**: The existing restaurant list, restaurant details and menus MUST keep their current behaviour and content, including the city name in the address

**Delivery**

- **FR-006**: Checkout MUST be rejected when the delivery city is neither the restaurant's city name nor one of its alternative names, ignoring letter case and surrounding spaces, with a reason that names the city the restaurant delivers in
- **FR-006a**: The current checkout page MUST show that reason in words, keeping what the customer entered
- **FR-007**: A rejection for the city MUST leave the basket unchanged and create no order or money hold

**Administration**

- **FR-008**: Administrators MUST be able to add a city with a name of 1 to 100 characters, unique ignoring letter case and surrounding spaces
- **FR-008a**: Administrators MUST be able to give a new city up to 5 alternative names of 1 to 100 characters. No name or alternative name may belong to two cities
- **FR-009**: Administrators MUST be able to deactivate and reactivate a city. Deactivation MUST be refused while the city has active restaurants
- **FR-010**: Only administrators MUST be able to add or change cities

**Data and contracts**

- **FR-011**: Existing restaurants MUST be given a city from the city name they already have, without losing any restaurant or needing manual steps
- **FR-012**: The sample data MUST include the cities and stay safe to load more than once
- **FR-013**: The interface contracts MUST be updated before the behaviour is built, with no breaking change to the current version

### Key Entities

- **City**: A place Methi serves, in India. Has a name, optional alternative names and an active flag. Names are unique across cities.
- **Restaurant**: Now belongs to one city instead of holding a city name as free text.

### Out of Scope

- New screens, including a city picker
- Countries, states and country selection
- Renaming, merging or deleting cities, changing alternative names after a city is added, and guessing at typing mistakes
- Adding restaurants or moving them between cities, so a newly added city stays empty for now
- Delivery areas, distances and PIN code checks
- Removing the current version of the restaurant list
- Saving a visitor's chosen city

## Success Criteria _(mandatory)_

### Measurable Outcomes

- **SC-001**: With the sample data, the city lists together contain every active restaurant exactly once
- **SC-002**: On the local environment, 95% of city and city restaurant requests are answered within 1 second
- **SC-003**: No order is created with a delivery city that is not the restaurant's city or one of its alternative names
- **SC-004**: An added or reactivated city is visible in the city list on the next request
- **SC-005**: All existing browsing, sign-in and ordering tests pass with unchanged behaviour, apart from test data whose delivery city does not match
- **SC-006**: 100% of attempts to change cities without the administrator role are refused

## Assumptions

- **India only**: no country is stored or chosen. All cities use India time, as in 002.
- **Starting cities**: the 11 cities already in the sample data. Alternative names: Bangalore (Bengaluru), Bombay (Mumbai), Calcutta (Kolkata), Madras (Chennai), Cochin (Kochi), Poona (Pune) and New Delhi (Delhi). They work for existing restaurants without manual steps in the Docker Compose environment.
- **Same name in two states**: not supported, because states are not stored.
- **City names**: in English.
- **Current app**: its checkout page is not redesigned here. Without the new message it would wrongly say the order could not be confirmed.
- **Design documents**: `docs/architecture/target-architecture.md` applies. If it conflicts with this spec, the design wins.
- **Existing features**: this builds on `002-browse-restaurants`, `003-sign-in` and `004-place-and-pay-order`.
