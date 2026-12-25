# App Pages Contract

## Routes

| Path               | Who may open it | Otherwise                                                     |
| ------------------ | --------------- | ------------------------------------------------------------- |
| `/restaurants`     | Everyone        |                                                               |
| `/restaurants/:id` | Everyone        |                                                               |
| `/profile`         | Signed in       | Not signed in: to sign-in, then back here                     |
| `/orders`          | `customer`      | Not signed in: as above. Wrong role: to `/no-access`          |
| `/delivery`        | `driver`        | As for `/orders`                                              |
| `/admin`           | `admin`         | As for `/orders`                                              |
| `/no-access`       | Everyone        | Says the account has no access, with a link to the list       |
| `/sign-in-problem` | Everyone        | Says sign-in is unavailable or failed, with "Sign in again"   |

`/no-access` keeps the address the user asked for in the address bar.

## Header, on every page

| State                   | Shows                                                                   |
| ----------------------- | ----------------------------------------------------------------------- |
| Loading the session     | The app name and restaurant link only                                   |
| Not signed in           | "Sign in" and "Create account"                                          |
| Signed in               | The user's name (link to `/profile`), links their roles allow, "Sign out" |
| Sign-in unavailable     | "Sign-in unavailable". Browsing keeps working                           |

"Sign in" and "Create account" bring the user back to the current page.

## Account page (`/profile`, heading "Account")

Name, email address and roles from `GET /api/v1/me`, with the shared loading and error states.

## Behaviour

- A sign-in attempt that has expired starts again once. Only a second failure shows `/sign-in-problem`.
- On a 401 from any `/api` request, the app reloads the session and, if it has ended, sends the user to sign in and back to the same page.
- The app keeps no token, password or session value in browser storage.
- Sign out submits a form to `/auth/logout` with the value of the `XSRF-TOKEN` cookie in `__RequestVerificationToken`.
