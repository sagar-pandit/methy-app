# Spec 007 brief: restaurant and menu management API

Input for `/speckit-specify`. Not yet a specification.

## Context

Restaurants and dishes exist only because a sample data script inserts them. Through the API an
administrator can change an existing dish's price and availability and a restaurant's opening hours,
and nothing else. Restaurant staff can change nothing. Spec 007 lets administrators add and change
restaurants, and lets administrators and restaurant staff manage menus, prices and hours
(`docs/architecture/flows/03`, ADR-005). Backend and contracts first, as with cities and restaurant
orders. Cancellation and refunds, first planned as 007, become spec 008; payment webhooks and
reconciliation become 009.

## Scope

**In**

1. **Restaurants (admin):** list and view all, inactive ones too; add; change name, cuisine, address
   and city; activate and deactivate. A new restaurant starts inactive.
2. **Menu (admin, any restaurant):** add, rename and reorder sections; add, change, reorder and
   remove dishes.
3. **Menu and hours (staff, own restaurant only):** the same menu changes, and the opening hours.
4. **Telling Ordering:** every change is published with the existing messages, so new restaurants
   and dishes can be ordered and removed ones cannot.

**Out**

- Screens, pictures, search, and importing menus in bulk.
- Staff changing the restaurant's name, address, city, status or staff links.
- Dish options and sizes, offers, holidays and delivery areas.
- Removing sections, restoring removed dishes, and a history of changes.
- Creating accounts or granting roles.

## User stories

| Priority | Story |
|---|---|
| P1 | An admin adds a restaurant, fills in its hours and menu, activates it, and a customer can order from it |
| P1 | Staff change their own menu: add, change and remove dishes and sections |
| P2 | Staff change their own opening hours |
| P2 | An admin changes a restaurant's details, or takes it offline and back |
| P3 | An admin finds a restaurant, inactive ones included, and sees all of its details |

## Rules that must hold

- Staff see and change only the restaurant they are linked to; the restaurant is never taken from
  the request.
- Nothing is deleted: a removed dish and a closed restaurant are marked inactive and versioned.
- An active restaurant is always in an active city, also when both change at once.
- A placed order keeps the names and prices it was placed with.
- Sending the same addition twice does not create two.

## Code it builds on

| Area | Where | Note |
|---|---|---|
| Admin API | `backend/src/Methi.Services.Catalog/Administration/` | follow `ManageStaff.cs`; `ChangeOpeningHours.cs` accepts only active restaurants today |
| Data | `.../Restaurants/`, `.../Data/` | most fields are `init` only; no uniqueness rules yet |
| Staff links | `.../Staffing/Staff.cs` | Catalog owns them, so no copy is needed |
| Messages | `.../Publishing/MenuSnapshots.cs` | `RestaurantChanged` and `MenuChanged` already carry what is needed |
| Copies | Ordering's `MenuCopy/` handlers | already add unknown restaurants and dishes |
| Gateway | `appsettings.json` | `/api/v1/staff/**` goes to Ordering; Catalog needs a narrower route |
| Contracts | `api/` | written first, versions bumped |

## Defaults to confirm in `/speckit-clarify`

1. Activating needs at least one opening period and one dish on the menu.
2. Same name and address in one city, same section name in a restaurant, or same dish name in a
   section: refused.
3. Staff cannot change the address, although flow 03 allows it: it decides which city's customers
   can order.
4. Staff keep access while their restaurant is inactive, so they can correct its menu.
5. Taking a restaurant offline lets its orders in progress finish.

## Success measures

- An admin can take a restaurant from nothing to its first order using the API alone.
- A menu change reaches checkout within 10 seconds.
- No staff member can read or change another restaurant's menu.
