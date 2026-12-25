# Feature Specification: Sign In

**Feature Branch**: `feature/003-sign-in`

**Created**: 2026-12-25

**Status**: Draft

**Input**: User description: "sign-in for 003-sign-in"

## Clarifications

### Session 2026-12-25

- Q: Must this feature let the driver client sign in without a browser? → A: No, that is left to the delivery feature
- Q: Does HTTPS also apply to traffic between Methy's own parts on the local machine? → A: No, only to what users reach: the app and the sign-in pages
- Q: Must sign-in also work in Kubernetes (Minikube), or only in Docker Compose? → A: Docker Compose only. Kubernetes follows later, with issue #86
- Q: Should the sign-in and registration pages match the Methy app's design? → A: No, they keep the identity tool's standard look and show the Methy name
- Q: If someone closes the browser and opens it again within 30 minutes, are they still signed in? → A: No, closing the browser signs them out
- Q: After 5 wrong passwords in a row, how long are further attempts on that account blocked? → A: 1 minute, growing with repeated failures up to 15 minutes, then the block clears by itself
- Q: Does signing out on one device also sign out the others? → A: No, only the current browser. An admin can end all sessions for an account

## User Scenarios & Testing _(mandatory)_

### User Story 1 - Sign in and out securely (Priority: P1)

A visitor with an account signs in, sees that they are signed in, and signs out again. Everything between their browser and Methy is encrypted.

**Why this priority**: Every later customer, restaurant, driver and admin journey needs to know who is asking. Nothing else in this feature works without it.

**Independent Test**: Sign in with a sample account, open the account page, reload it, sign out and check that the account page is closed again.

**Acceptance Scenarios**:

1. **Given** a visitor who is not signed in, **When** they choose to sign in and enter correct details, **Then** they return to the page they were on and see that they are signed in
2. **Given** wrong details, **When** the visitor tries to sign in, **Then** they stay on the sign-in page with a message that does not say whether the account exists
3. **Given** a signed-in user, **When** they open their account page, **Then** they see their own name, email address and roles
4. **Given** a signed-in user, **When** they reload the page or open Methy in a new tab, **Then** they are still signed in
5. **Given** a signed-in user, **When** they sign out, **Then** they can no longer open protected pages, and signing in again asks for their details
6. **Given** an address that starts with `http://`, **When** a visitor opens it, **Then** they are moved to the secure address before any page content or personal data is exchanged

---

### User Story 2 - Create a customer account (Priority: P2)

A new visitor creates their own account with an email address and a password, and is signed in.

**Why this priority**: Customers need to be able to join without help. Signing in can be built and shown with sample accounts first.

**Independent Test**: Create an account with a new email address and check that the visitor is signed in as a customer.

**Acceptance Scenarios**:

1. **Given** a visitor without an account, **When** they register with a name, email address and acceptable password, **Then** they are signed in with the customer role
2. **Given** an email address that already has an account, **When** a visitor registers with it, **Then** no second account is created and they are told how to continue
3. **Given** a password that does not meet the rules, **When** a visitor submits it, **Then** they see which rule it fails

---

### User Story 3 - Only the right people get in (Priority: P3)

Each protected page and request is open only to signed-in users with the right role.

**Why this priority**: It protects the areas that later features fill. Those areas are still empty, so it follows sign-in itself.

**Independent Test**: With one sample account per role, try every protected page and request, both in the app and directly, and compare with the access table in FR-012.

**Acceptance Scenarios**:

1. **Given** a visitor who is not signed in, **When** they open a protected page by its link, **Then** they are asked to sign in and then land on that page
2. **Given** a signed-in user without the needed role, **When** they open a protected page, **Then** they see that they do not have access, and are not asked to sign in again
3. **Given** a protected request sent without signing in, or with forged or expired proof of identity, **When** it reaches Methy, even without going through the app, **Then** it is refused
4. **Given** a request that changes something, **When** it is triggered by another website using the user's signed-in browser, **Then** it is refused and nothing changes
5. **Given** a visitor who is not signed in, **When** they browse restaurants and menus, **Then** everything works as before

---

### User Story 4 - Stay signed in, and know when you are not (Priority: P4)

A user who is active is not interrupted. A user whose session has ended is told so and can sign in again without losing their place.

**Why this priority**: Sign-in works without it, but sudden or silent sign-outs make the app look broken.

**Independent Test**: Shorten the time limits, then check renewal while active, expiry while idle, and what happens when an administrator disables the account.

**Acceptance Scenarios**:

1. **Given** an active user, **When** their short-lived proof of identity runs out, **Then** it is renewed without them noticing
2. **Given** a session that has ended, **When** the user does something protected, **Then** they are asked to sign in and return to the same page
3. **Given** a signed-in user, **When** the part of Methy that handles their session restarts, **Then** they are still signed in
4. **Given** sign-in cannot be reached, **When** a visitor tries to sign in, **Then** they see a plain message and a way to try again, and browsing still works

---

### Edge Cases

- **Return address**: after signing in, users are only sent to pages inside Methy, whatever the link says.
- **Sign-in abandoned**: a visitor who closes or goes back from the sign-in page remains a visitor, and can start again.
- **Old sign-in page**: submitting a sign-in page that has been open too long starts sign-in again instead of showing a technical error.
- **Signed out in another tab**: the next protected action in other tabs asks the user to sign in.
- **Account with several roles**: the user gets everything that any of their roles allows.
- **Disabled account or removed role**: takes effect within 5 minutes, even for someone already signed in.
- **Too many wrong passwords**: attempts on that account are blocked for a time (FR-006), even with the right password, and the message does not say whether the account exists.
- **Session storage unavailable**: signed-in users are asked to try later, and public browsing still works.
- **Untrusted certificate**: a developer who has not completed the one-time local setup can find the step in the project's instructions.

## Requirements _(mandatory)_

### Functional Requirements

**Accounts and sessions**

- **FR-001**: Visitors MUST be able to sign in with an email address and password, and sign out
- **FR-002**: Visitors MUST be able to create their own account, which gets the customer role only
- **FR-003**: There MUST be four roles: customer, restaurant staff, driver and admin. One account may have several
- **FR-004**: The system MUST provide repeatable sample accounts covering each role. Their passwords MUST NOT be stored in the repository
- **FR-005**: Passwords MUST have at least 12 characters and MUST NOT equal the email address
- **FR-006**: After 5 wrong passwords in a row, the system MUST block further attempts on that account for 1 minute. Repeated failures MUST make the block longer, up to 15 minutes. The block MUST clear by itself
- **FR-007**: Signing out MUST end the current browser's session in every place it is stored, so that it cannot be used again. Sessions on the user's other devices MUST stay signed in
- **FR-007a**: An admin MUST be able to end all sessions for an account, using the identity tool's console. This takes effect within 5 minutes
- **FR-008**: A session MUST end after 30 minutes without activity and after 10 hours in any case. Both limits MUST be configurable
- **FR-008a**: Closing the browser MUST sign the user out of that browser. The app MUST NOT offer "Remember me". A browser set to restore its previous session may keep the user signed in, within the limits in FR-008
- **FR-009**: Sessions MUST survive a restart of the gateway and work when more than one copy of it runs

**Access**

- **FR-010**: Browsing restaurants and menus MUST stay available without signing in
- **FR-011**: The browser MUST NOT be able to read, or keep in its storage, anything that proves identity to Methy's services. The old code that reads a token from browser storage MUST be removed
- **FR-012**: Protected areas MUST be open as follows, and closed to everyone else:

  | Area          | Who may open it     |
  | ------------- | ------------------- |
  | Account       | Any signed-in user  |
  | Orders        | Customers           |
  | Delivery      | Drivers             |
  | Admin         | Admins              |

- **FR-013**: Every service behind the gateway MUST check for itself who is calling before serving a protected request. At least one protected request, returning the caller's own account details, MUST be handled this way
- **FR-014**: The system MUST refuse state-changing requests that do not come from the Methy app itself (cross-site request forgery protection)
- **FR-015**: The app MUST tell "you need to sign in" apart from "you do not have access"

**Secure connections**

- **FR-016**: All traffic between users and Methy, including sign-in pages, MUST use HTTPS, and plain HTTP requests MUST NOT be served content. Traffic between Methy's own parts inside the local stack MAY stay unencrypted, and that traffic MUST NOT be reachable from other machines
- **FR-017**: The app and all its requests MUST be served from one address, through the gateway
- **FR-018**: Before any sign-in code is merged, and once HTTPS works, the temporary plain-HTTP exception in the project constitution (Principle V) MUST be replaced by the rule in FR-016
- **FR-019**: The project's existing automated checks (end-to-end, accessibility, security scan and load test) MUST keep passing over secure connections

**Quality**

- **FR-020**: Every page and state in this feature, including the sign-in and registration pages, MUST be usable by keyboard and screen reader and pass the project's automated accessibility checks
- **FR-020a**: The sign-in and registration pages MUST use the identity tool's standard look and show the Methy name. A custom theme is not part of this feature
- **FR-021**: Sign-ins, failed sign-ins, sign-outs and refused requests MUST be recorded with enough context to investigate them. Passwords, session identifiers and proofs of identity MUST never be recorded
- **FR-022**: No password, key or certificate may be committed to the repository

### Key Entities

- **Account**: A person who can sign in. Has a name, email address, password and roles, and can be disabled.
- **Role**: What an account may do: customer, restaurant staff, driver or admin.
- **Session**: One signed-in browser. Belongs to one account, which may have several. Ends on sign-out, when the browser closes, when an admin ends it or when a time limit passes.

### Out of Scope

- Sign-in for the driver client or anything else without a browser (left to the delivery feature)
- Sign-in and HTTPS in Kubernetes (Minikube). This feature covers Docker Compose only; Kubernetes follows with [issue #86](https://github.com/sagar-pandit/methy-app/issues/86)
- Password reset, email confirmation and other email (Methy cannot send email yet)
- Sign-in with Google or other outside providers, and two-step verification
- Editing a profile, saved addresses and deleting an account
- Screens for managing accounts and roles (administrators use the identity tool's own console)
- Linking staff to a restaurant, and checking ownership of orders or restaurants (no such data is protected yet)
- Restaurant staff screens, and content for the orders, delivery and admin areas

## Success Criteria _(mandatory)_

### Measurable Outcomes

- **SC-001**: A user with an account can sign in and be back on their page in under 30 seconds
- **SC-002**: A new visitor can create an account and be signed in in under 2 minutes
- **SC-003**: 100% of the combinations of role (including not signed in) and protected area or request give the result in FR-012
- **SC-004**: After signing in, browser storage and page scripts hold no proof of identity that Methy's services accept
- **SC-005**: No page or request from a user is answered with content over plain HTTP
- **SC-006**: On the local environment, the sign-in check adds no noticeable delay: 95% of protected pages show their content within 1 second
- **SC-007**: Restaurant and menu browsing passes all its existing tests unchanged in behaviour
- **SC-008**: A developer can start the whole local environment with secure connections by following the written instructions, with at most one extra one-time step

## Assumptions

- **Approved design**: `docs/architecture/target-architecture.md`, ADR-002 and `docs/architecture/flows/01-sign-in.md` apply. If they conflict with this spec, the design wins.
- **Accounts**: the identity provider named in ADR-002 holds accounts, passwords and roles. Methy keeps no user database of its own.
- **Email addresses**: they are not confirmed, which is acceptable only because Methy runs locally with no real users.
- **Account discovery**: sign-in does not reveal whether an account exists, but registration does, because it cannot create a second account for the same email address. Hiding that needs email, so it is accepted for now.
- **Time limits**: 30 minutes idle and 10 hours in total are the identity provider's usual defaults.
- **Staff, drivers and admins**: they do not register themselves. Their accounts are sample accounts or are created by an admin.
- **Certificates**: the local environment uses a certificate that each developer trusts once on their own machine. No bought or public certificate is needed.
- **Language**: the app is in English only.
- **Existing features**: this builds on `002-browse-restaurants`, which left serving the app from the gateway and removing the old token code to this feature.
