# Profile Feature

The account page of the signed-in user.

## What it does

- Shows the name, email address and roles, from `GET /api/v1/me`. Ordering answers it, through the
  gateway.
- Shows loading and error states with one automatic retry, like the other pages.

The page is read-only. Changing details, saved addresses, payment methods and notification settings
are not built.

## Files

- `profile.page.ts`, `.html`, `.scss` — the page
- `account.models.ts` — the answer of `GET /api/v1/me`

## Route

- `/profile` — any signed-in user. A visitor is asked to sign in and then returns here
  (`core/auth/auth.guard.ts`).
