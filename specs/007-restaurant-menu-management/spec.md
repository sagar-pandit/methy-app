# Feature Specification: Restaurant and Menu Management

**Feature Branch**: `feature/007-restaurant-menu-management`

**Created**: 2026-12-26

**Status**: Draft

**Input**: User description: "Restaurant and menu management API, spec 007. Use specs/007-restaurant-menu-management/brief.md as the input." The brief: administrators add and change restaurants; administrators and restaurant staff manage menus, prices and opening hours. Backend and contracts first; screens come later.

## Clarifications

### Session 2026-12-26

- Q: What must a restaurant have before it can be activated? → A: At least one opening period and one dish.
- Q: May staff change their restaurant's address, as flow 03 allows? → A: No, only administrators; the address's city decides whose orders are accepted.
- Q: Can staff be linked to a restaurant before it is activated? → A: No. As in spec 006, linking needs an active restaurant, so an administrator enters the first menu.
- Q: What happens when someone saves over a change made since they last looked? → A: The later save wins for the fields it sends; only changes at the same moment are refused.
- Q: May the last dish or all opening hours of an active restaurant be removed? → A: Yes. It stays active and shows as empty or closed.

## User Scenarios & Testing _(mandatory)_

Administrators and restaurant staff use the system's interface directly in this feature, without
screens. Customers use the pages they already have.

### User Story 1 - Open a new restaurant (Priority: P1)

An administrator adds a restaurant, gives it opening hours and a menu, and activates it. Customers
can then find it and order from it.

**Why this priority**: Today a restaurant or dish can be added only by a technical script, so Methi
cannot grow without a developer.

**Independent Test**: Starting from nothing, add a restaurant with hours, a section and a dish,
activate it, and place an order from it as a customer.

**Acceptance Scenarios**:

1. **Given** an administrator, **When** they add a restaurant with a name, cuisine, address and city, **Then** it is saved as inactive and customers do not see it
2. **Given** an inactive restaurant, **When** the administrator sets its hours and adds a section and a dish, **Then** they are saved and customers still do not see it
3. **Given** an inactive restaurant with hours, a dish and an active city, **When** the administrator activates it, **Then** customers of that city see it with its menu and can order from it
4. **Given** a restaurant without opening hours or without any dish, **When** the administrator activates it, **Then** it is refused and they are told what is missing
5. **Given** a restaurant in an inactive city, **When** the administrator activates it, **Then** it is refused

---

### User Story 2 - Staff manage their menu (Priority: P1)

A staff member adds, changes and removes dishes and sections of the restaurant they work at, without
asking an administrator.

**Why this priority**: Menus and prices change often, and the restaurant knows them best.

**Independent Test**: As linked staff, view the menu, add a section and a dish, change its price,
remove it, and see each change on the customer's menu page.

**Acceptance Scenarios**:

1. **Given** a linked staff member, **When** they view their restaurant, **Then** they see its details, hours and whole current menu, including sections that have no dishes yet
2. **Given** a section, **When** they add a dish with a name, description, price and whether it is vegetarian, **Then** customers see it in that section and can order it
3. **Given** a dish, **When** they change its name, description, price, vegetarian mark, availability or position, **Then** customers see the change and new orders use it
4. **Given** a dish in a customer's basket, **When** staff remove the dish, **Then** customers no longer see it, and a checkout with it is refused
5. **Given** a dish or section of another restaurant, **When** staff try to change it, **Then** they are told it was not found
6. **Given** a person with the staff role but no active link, **When** they make any of these requests, **Then** they are refused

---

### User Story 3 - Staff change their opening hours (Priority: P2)

A staff member replaces the weekly opening hours of their restaurant.

**Why this priority**: Wrong hours bring orders nobody can answer, but hours change less often than
menus.

**Independent Test**: As linked staff, replace the week and see the restaurant open and close
accordingly.

**Acceptance Scenarios**:

1. **Given** a linked staff member, **When** they send a new week of hours, **Then** it replaces the old one and customers see it
2. **Given** hours that leave the restaurant closed now, **When** a customer checks out, **Then** the order is refused as closed

---

### User Story 4 - Change or close a restaurant (Priority: P2)

An administrator corrects a restaurant's details, takes it offline, or brings it back.

**Why this priority**: Mistakes and closures happen, but only after a restaurant exists.

**Independent Test**: Change a restaurant's name and address, deactivate it, see customers lose it,
and activate it again.

**Acceptance Scenarios**:

1. **Given** a restaurant, **When** the administrator changes its name, cuisine, address or city, **Then** customers see the new details and earlier orders keep the old ones
2. **Given** an active restaurant, **When** the administrator deactivates it, **Then** customers no longer see it and cannot order from it, and its orders in progress can still be finished
3. **Given** a deactivated restaurant that is complete, **When** the administrator activates it, **Then** it returns with its menu and hours

---

### User Story 5 - Find a restaurant (Priority: P3)

An administrator lists restaurants, inactive ones included, and opens one to see everything about it.

**Why this priority**: The other stories can be done by keeping the reference returned when a
restaurant is added; a list makes daily work practical.

**Independent Test**: List restaurants, find an inactive one, and open it.

**Acceptance Scenarios**:

1. **Given** active and inactive restaurants, **When** the administrator lists them, **Then** they get pages sorted by name that show which are active, and can limit them to a city or to active or inactive ones
2. **Given** any restaurant, **When** the administrator opens it, **Then** they see its details, hours and whole current menu

---

### Edge Cases

- The same addition is sent twice, also at the same moment: one restaurant, section or dish is created and the other request is told it exists
- Two people change the same dish or restaurant at the same moment: one change is saved and the other person is told to try again
- Someone saves a change after another person changed the same record: the fields they send are saved, the others keep the other person's values
- A city is deactivated at the moment a restaurant in it is activated: one of the two is refused
- An active restaurant is moved to an inactive city: refused
- The last dish of an active restaurant is removed, or its hours are emptied: allowed; it stays active and customers see an empty menu or a closed restaurant
- Staff of a deactivated restaurant change its menu: allowed, and customers see it once it is active
- A removed dish is added again under the same name: allowed, as a new dish
- A removed dish is changed: it is not found; removing it again succeeds and changes nothing
- A staff member is removed: their next request is refused
- A name is only spaces, a price is zero, negative, too high or has more than two decimals: refused with the reason
- The ordering part is down when a menu changes: the change takes effect there once it is back

## Requirements _(mandatory)_

### Functional Requirements

**Restaurants**

- **FR-001**: Administrators MUST be able to add a restaurant with a name, cuisine, address line, pincode and known city; it MUST start inactive, without hours or menu
- **FR-002**: Administrators MUST be able to change a restaurant's name, cuisine, address line, pincode and city, any of them alone
- **FR-003**: Administrators MUST be able to activate and deactivate a restaurant; repeating either MUST succeed and change nothing
- **FR-004**: Activating MUST be refused, saying what is missing, unless the restaurant has at least one opening period and one dish on its menu
- **FR-005**: An active restaurant MUST always belong to an active city, also when the restaurant and the city change at the same moment
- **FR-006**: Two restaurants in one city MUST NOT have the same name and address line
- **FR-007**: Administrators MUST be able to list all restaurants in pages, limited to a city or to active or inactive ones, and to view any restaurant with its details, hours and whole current menu

**Menus and hours**

- **FR-008**: Administrators for any restaurant, and staff for their own, MUST be able to add a menu section, rename it and change its position
- **FR-009**: Administrators for any restaurant, and staff for their own, MUST be able to add a dish to a section, change its name, description, price, vegetarian mark, availability and position, and remove it
- **FR-010**: Section names in one restaurant, and names of current dishes in one section, MUST be unique, ignoring case
- **FR-011**: A removed dish MUST be marked removed instead of deleted, MUST disappear from every menu view, and MUST NOT be changeable
- **FR-012**: Administrators for any restaurant, and staff for their own, MUST be able to replace the weekly opening hours, also while the restaurant is inactive
- **FR-013**: New sections and dishes MUST come last unless a position is given
- **FR-014**: Existing requests to change a dish's price or availability and a restaurant's hours MUST keep working as before

**Access**

- **FR-015**: Staff requests MUST need both the restaurant staff role and an active link, and MUST act only on the linked restaurant, which is never taken from the request
- **FR-016**: Staff requests about another restaurant's section or dish MUST be answered as not found
- **FR-017**: Staff MUST NOT be able to change the restaurant's name, cuisine, address, city, status or staff links
- **FR-018**: Staff MUST keep this access while their restaurant is inactive

**Effects elsewhere**

- **FR-019**: Every change MUST reach the ordering part, so that new orders use current dishes, prices, hours and status; changes made while it is down MUST arrive later
- **FR-020**: Placed orders MUST keep the names, prices and address they were placed with, and orders in progress MUST be able to finish after a restaurant is deactivated

**Contracts and operation**

- **FR-021**: New and changed requests MUST be described in the published contracts before they are built, with version changes
- **FR-022**: All input MUST be checked, and a refusal MUST say what to correct
- **FR-024**: A change MUST alter only the fields it sends; of changes to the same record at the same moment, one MUST be saved and the others MUST be told to try again
- **FR-023**: Each change MUST be recorded with who made it and be measurable

### Key Entities

- **Restaurant**: name, cuisine, address, city, whether it is active, weekly hours and menu
- **Menu section**: a named, ordered group of dishes in one restaurant
- **Dish**: name, description, price, vegetarian mark, availability, position, and whether it was removed
- **Staff link**: which person works at which restaurant; exists since spec 006 and decides what staff may change

## Out of Scope

- Screens for administrators or staff
- Pictures, dish options and sizes, offers, holidays and special hours, delivery areas
- Search by text, bulk import and export
- Removing sections (one without dishes is hidden from customers), moving a dish to another section, and restoring a removed dish
- A history of changes that can be viewed or undone
- Staff changing restaurant details, status or staff links
- Creating accounts and granting roles

## Success Criteria _(mandatory)_

### Measurable Outcomes

- **SC-001**: An administrator can take a restaurant from nothing to its first customer order without a script or a developer
- **SC-002**: With all parts running, 95% of menu, hours and status changes apply to new orders within 10 seconds
- **SC-003**: 100% of attempts by staff to read or change another restaurant's menu or hours are refused
- **SC-004**: In 100% of test runs, sending the same addition several times at once creates exactly one record
- **SC-005**: In 100% of test runs, no active restaurant is in an inactive city
- **SC-006**: After the ordering part is stopped and restarted, no menu change is lost
- **SC-007**: Browsing, sign-in, ordering, city and restaurant order features pass their existing tests with unchanged behaviour

## Assumptions

- **Approved design**: `docs/architecture/target-architecture.md`, flow 03 and ADR-005 apply. If they conflict with this spec, the design wins, except where a clarification below says otherwise.
- **Prices**: in Indian rupees, above zero, at most 100,000 with two decimals, as today.
- **Positions**: whole numbers; two entries with the same position are sorted by name.
- **Sample data**: the existing sample restaurants stay and can be managed like any other.
