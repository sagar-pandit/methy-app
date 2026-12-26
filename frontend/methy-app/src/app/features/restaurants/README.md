# Restaurants Feature

Browse restaurants and read their menus, without signing in.

## Pages

| Route              | Component               | Shows                                                       |
| ------------------ | ----------------------- | ----------------------------------------------------------- |
| `/restaurants`     | `RestaurantsPage`       | 20 restaurants a page, open ones first; `?page=2` and so on |
| `/restaurants/:id` | `RestaurantDetailsPage` | Address, opening hours and menu of one restaurant           |

The shapes of the API answers are in `restaurant.models.ts`. Loading, not-found, "too many requests" and
error states come from [`shared/request-status`](../../shared/request-status/), which also handles the one
automatic retry.

Customers see "Add to basket" beside each available item; it comes from [`basket`](../basket/).
