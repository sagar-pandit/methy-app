# Feature Specification: Browse Restaurants and Menus

**Feature Branch**: `feature/002-browse-restaurants`

**Created**: 2026-12-24

**Status**: Draft

**Input**: User description: "Browse restaurants and menus. A visitor, without signing in, can see a paged list of restaurants, tell which are open or closed now, open a restaurant, and view its menu with prices and which items are unavailable. The app shows clear loading, empty, not-found, "too many requests" and error states. Restaurants and menus come from sample data. All requests go through the gateway. Follow docs/architecture/target-architecture.md and docs/architecture/flows/02-browse-restaurants.md. Out of scope: sign-in, cart and ordering, staff editing menus, messaging between services, search and filters."

## Clarifications

### Session 2026-12-24

- Q: Which single currency should all menu prices use? → A: Indian rupee (INR, ₹)
- Q: Should all restaurants use India time, or should each restaurant have its own time zone? → A: All restaurants use India time (IST)
- Q: Should each menu item show whether it is vegetarian or non-vegetarian? → A: Yes, every item is marked as one or the other, with text as well as colour
- Q: Can a menu item come in several sizes with different prices, such as half and full plate? → A: No, each item has one price, and sizes are listed as separate items

## User Scenarios & Testing _(mandatory)_

### User Story 1 - Browse the restaurant list (Priority: P1)

A visitor opens Methy without signing in and sees which restaurants exist and which are open now. They move through the list page by page.

**Why this priority**: It is the entry point to the product. Every later customer journey starts here.

**Independent Test**: Load the sample data, open the restaurant list without signing in, and check the restaurants, their open or closed status and the paging.

**Acceptance Scenarios**:

1. **Given** the sample data is loaded, **When** a visitor who is not signed in opens the restaurant list, **Then** they see up to 20 restaurants, each with its name, cuisine, and open or closed status
2. **Given** both open and closed restaurants exist, **When** the list is shown, **Then** open restaurants come first, and each group is sorted by name
3. **Given** there are more than 20 restaurants, **When** the visitor goes to the next page, **Then** they see the next restaurants, with none from the previous page repeated, and can go back
4. **Given** the visitor is on the last page, **When** they look at the paging controls, **Then** they cannot move further forward
5. **Given** there are no restaurants, **When** the visitor opens the list, **Then** they see a message that no restaurants are available, not an error

---

### User Story 2 - View a restaurant and its menu (Priority: P2)

A visitor picks a restaurant and sees its details and menu, including prices and which items cannot be ordered at the moment.

**Why this priority**: The menu is what helps a visitor choose. It depends on having restaurants to pick from.

**Independent Test**: Open a sample restaurant by its direct link and check its details, menu sections, prices and unavailable items.

**Acceptance Scenarios**:

1. **Given** a restaurant in the list, **When** the visitor selects it, **Then** they see its name, cuisine, address, opening hours, open or closed status, and menu
2. **Given** a restaurant with a menu, **When** the menu is shown, **Then** items are grouped into sections, each with a name, description, price and a vegetarian or non-vegetarian mark
3. **Given** a menu item is unavailable, **When** the menu is shown, **Then** the item stays visible with its price and is marked unavailable in text, not by colour alone
4. **Given** a closed restaurant, **When** the visitor opens it, **Then** they can still read the full menu and clearly see that it is closed
5. **Given** a restaurant without menu items, **When** the visitor opens it, **Then** they see its details and a message that the menu is empty
6. **Given** a link to a restaurant, **When** a visitor opens it directly or refreshes the page, **Then** they see that same restaurant

---

### User Story 3 - Understand what is happening when something goes wrong (Priority: P3)

When a page is slow, missing or failing, the visitor sees what happened and what they can do next.

**Why this priority**: Browsing works without it, but a blank or frozen page loses the visitor's trust. Later features reuse the same states.

**Independent Test**: Trigger each condition in turn (slow response, unknown restaurant, request limit reached, service stopped) and check the message and the way forward.

**Acceptance Scenarios**:

1. **Given** content has not arrived yet, **When** the visitor waits, **Then** they see a loading indicator
2. **Given** a link to a restaurant that does not exist, **When** the visitor opens it, **Then** they see that it was not found and a link back to the list
3. **Given** the visitor has exceeded the request limit, **When** they load more content, **Then** they see a message to wait, and the app tries again by itself once the wait is over
4. **Given** restaurant information cannot be reached, **When** the visitor opens a page, **Then** they see a plain error message without technical details and a way to try again
5. **Given** an error is shown and the problem has been fixed, **When** the visitor tries again, **Then** the content appears without reloading the whole app

---

### Edge Cases

- **Hours past midnight**: a restaurant open 18:00 to 02:00 on Friday is open at 01:00 on Saturday.
- **Exact boundaries**: a restaurant is open at its opening time and closed at its closing time.
- **Visitor in another time zone**: status and opening hours follow India time, not the visitor's device.
- **Split or missing hours**: a restaurant can have several opening periods in a day, or none.
- **Page beyond the end**: a valid page number past the last page shows an empty result with a way back to the first page, not an error.
- **Invalid page or restaurant reference**: rejected as invalid and never treated as a system failure. The app shows a way back to the list.
- **Status changes while the page is open**: the page shows the status from when it was loaded. A refresh updates it.
- **Repeated limit**: if the automatic retry is also limited, the app stops retrying and lets the visitor try again.
- **Inactive restaurants and items**: never shown. An inactive restaurant's link behaves as not found.

## Requirements _(mandatory)_

### Functional Requirements

**Browsing**

- **FR-001**: Visitors MUST be able to view the restaurant list, restaurant details and menus without signing in
- **FR-002**: The system MUST return the list in pages of 20 by default and tell the visitor whether more pages exist
- **FR-003**: The list MUST show open restaurants first, then sort by name, with a stable order for equal names
- **FR-004**: Each list entry MUST show the restaurant's name, cuisine, and open or closed status
- **FR-005**: The restaurant page MUST show the name, cuisine, address, weekly opening hours, open or closed status, and menu
- **FR-006**: The menu MUST group items into sections in the order set by the restaurant, and show each item's name, description, price in Indian rupees (₹), availability, and whether it is vegetarian or non-vegetarian. The vegetarian mark MUST use text as well as colour
- **FR-006a**: Each menu item MUST have exactly one price. Different sizes of a dish are separate items, for example "Biryani (half)" and "Biryani (full)"
- **FR-007**: Unavailable items MUST stay visible and be marked as unavailable
- **FR-008**: Every restaurant MUST have its own link that can be opened directly

**Open or closed status**

- **FR-009**: The system MUST work out the status from the restaurant's opening hours and the current India time (IST) when the request is made
- **FR-010**: Opening hours MUST support several periods per day, days with none, and periods that run past midnight

**States and errors**

- **FR-011**: The app MUST show distinct loading, empty, not-found, "too many requests" and general error states
- **FR-012**: An empty list MUST be treated as a successful result, not as not-found or an error
- **FR-013**: The system MUST reject page numbers outside 1 to 10,000, page sizes outside 1 to 50 and malformed restaurant references, and say which value is invalid and why
- **FR-014**: The system MUST limit how many requests one visitor can make in a period and say how long to wait. The limit MUST be configurable
- **FR-015**: After reaching the limit, the app MUST wait the stated time and retry once automatically
- **FR-016**: Error messages MUST NOT reveal internal details

**Data and boundaries**

- **FR-017**: The system MUST provide repeatable sample data that covers open, closed, past-midnight, unavailable-item and empty-menu cases, and enough restaurants for at least three pages
- **FR-018**: Loading the sample data more than once MUST NOT create duplicates
- **FR-019**: The app MUST request all restaurant information through the gateway, never directly from the service that owns it
- **FR-020**: Restaurants and menu items marked inactive MUST NOT be shown

**Quality**

- **FR-021**: Every page and state in this feature MUST be usable by keyboard and screen reader, and pass the project's automated accessibility checks
- **FR-022**: Failures MUST be recorded with enough context to trace one visitor request from the gateway to the service that handled it

### Key Entities

- **Restaurant**: A place that sells food. Has a name, cuisine, address and active flag, with opening periods and menu sections.
- **Opening period**: A day of the week with opening and closing times, in India time. It may end the next day.
- **Menu section**: A named, ordered group of items in one restaurant's menu, for example "Starters".
- **Menu item**: Something on the menu. Has a name, description, one price, vegetarian or non-vegetarian mark, availability and active flag. _Unavailable_ means shown but temporarily not for sale; _inactive_ means removed from the menu.

### Out of Scope

- Sign-in and accounts
- Cart, checkout and ordering
- Staff changing menus, hours or restaurant details
- Messages between services
- Search, filters, ratings, distance and choice of sort order
- Photos of restaurants and dishes
- Item sizes with their own prices, and paid extras

## Success Criteria _(mandatory)_

### Measurable Outcomes

- **SC-001**: From opening the app, a visitor can reach any restaurant on the first page and read its menu in no more than 2 selections
- **SC-002**: On the local environment, with one visitor and the sample data, 95% of list and menu pages show their content within 1 second
- **SC-003**: The open or closed status is correct in 100% of the test cases for boundaries, past-midnight periods, split hours and visitors in other time zones
- **SC-004**: Going through all pages while no restaurant changes status shows every active sample restaurant exactly once
- **SC-005**: Each of the five states in FR-011 can be triggered in a test and shows its own message, and none leaves a blank page
- **SC-006**: A visitor browsing normally (up to 60 requests a minute) never reaches the request limit
- **SC-007**: The list, restaurant page and every state have no violations in the automated accessibility checks

## Assumptions

- **Page size**: 20 suits the list, and 50 is a safe maximum.
- **Currency**: the whole platform uses Indian rupees (INR) only, and the sample restaurants are in India.
- **Tax**: the price shown is the full price. Tax is out of scope in the approved design.
- **Items with egg**: marked as non-vegetarian.
- **Time zone**: all restaurants use India time (IST), which has no clock changes.
- **Paging and status**: if a restaurant opens or closes while a visitor is paging, it may move between pages. This is acceptable.
- **Visitor identity for limits**: without sign-in, visitors are told apart by network address, so people sharing one address share a limit.
- **Language**: the app is in English only.
- **Holidays**: special hours are not supported. Only the weekly schedule applies.
- **Load**: the full target of 5,800 requests per second is proven in build step 5, not here.
- **Existing scaffold**: this feature builds on the gateway, Catalog service, app and local environment from `001-folder-structure-scaffolding`.
- **Design documents**: `docs/architecture/target-architecture.md` and `docs/architecture/flows/02-browse-restaurants.md` apply. If they conflict with this spec, the design wins.
