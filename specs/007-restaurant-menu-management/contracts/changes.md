# Contract changes

Full descriptions go into `api/catalog-service.openapi.yml` (0.6.0) and `api/gateway.openapi.yml`
(0.8.0). `api/messaging.asyncapi.yml` does not change.

## Administrators, role `admin`

| Request | Body | Success | Refusals |
|---|---|---|---|
| `GET /api/v1/admin/restaurants` | query: `cityId`, `isActive`, `page`, `pageSize` | 200 page | 400 |
| `POST /api/v1/admin/restaurants` | `name`, `cuisine`, `addressLine`, `pincode`, `cityId` | 201 restaurant | 400, 409 exists |
| `GET /api/v1/admin/restaurants/{restaurantId}` | | 200 restaurant | 404 |
| `PATCH /api/v1/admin/restaurants/{restaurantId}` | any of the above, `isActive` | 200 restaurant | 400, 404, 409 |
| `PUT /api/v1/admin/restaurants/{restaurantId}/opening-hours` | as today | 204 | 400, 404, 409 |
| `POST /api/v1/admin/restaurants/{restaurantId}/menu-sections` | `name`, `position`? | 201 section | 400, 404, 409 exists |
| `PATCH /api/v1/admin/menu-sections/{sectionId}` | `name`, `position` | 200 section | 400, 404, 409 |
| `POST /api/v1/admin/menu-sections/{sectionId}/items` | dish | 201 dish | 400, 404, 409 exists |
| `PATCH /api/v1/admin/menu-items/{itemId}` | any dish field | 200 dish | 400, 404, 409 |
| `DELETE /api/v1/admin/menu-items/{itemId}` | | 204, also when repeated | 404, 409 |

## Staff, role `restaurant-staff` and an active link

| Request | Same as |
|---|---|
| `GET /api/v1/staff/restaurant` | the administrator's view |
| `PUT /api/v1/staff/restaurant/opening-hours` | opening hours |
| `POST /api/v1/staff/restaurant/menu-sections` | add section |
| `PATCH /api/v1/staff/restaurant/menu-sections/{sectionId}` | change section |
| `POST /api/v1/staff/restaurant/menu-sections/{sectionId}/items` | add dish |
| `PATCH /api/v1/staff/restaurant/menu-items/{itemId}` | change dish |
| `DELETE /api/v1/staff/restaurant/menu-items/{itemId}` | remove dish |

All requests: 401 when not signed in, 403 without the role or, for staff, the link.

## Shapes

- **Restaurant**: `id`, `name`, `cuisine`, `addressLine`, `pincode`, `cityId`, `city`, `isActive`,
  `openingPeriods`, `menuSections`
- **Section**: `id`, `name`, `position`, `items` (current dishes, possibly none)
- **Dish**: `id`, `name`, `description`, `price`, `isVegetarian`, `isAvailable`, `position`, `version`
- **New dish**: `name`, `price` and `isVegetarian` are required; `description`, `isAvailable` and
  `position` are optional
- **Page**: `items` (`id`, `name`, `cuisine`, `cityId`, `city`, `isActive`), `page`, `pageSize`, `totalCount`

## Changed answers

- `PATCH /api/v1/admin/menu-items/{itemId}` accepts and returns the other dish fields too.
- `PUT .../opening-hours` also works for an inactive restaurant, which was 404.
- `PATCH /api/v1/admin/cities/{cityId}` can answer 409 when a restaurant in it changes at the same moment.
