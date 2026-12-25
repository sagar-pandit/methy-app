# App Pages

| Address        | Who             | Shows                                                                                   |
| -------------- | --------------- | --------------------------------------------------------------------------------------- |
| `/restaurants/:id` | Anyone      | Each available item has "Add to basket". Visitors are sent to sign in and back. Signed-in users without the customer role do not see the button |
| `/basket`      | Customer        | Restaurant, closed notice, items with quantity controls and remove, total, "Check out". Items that are unavailable or removed are marked and block checkout |
| `/checkout`    | Customer        | Address line, city, PIN code, mobile number (last ones filled in), payment test method, total, "Place order". A refusal says why; changed prices show old and new |
| `/orders`      | Customer        | Orders newest first, 20 a page: restaurant, total, time, status. Empty state             |
| `/orders/:id`  | Customer        | Items, total, address, phone, status, cancellation reason and whether held money was released. Refreshes itself until cancelled and released |

The header shows "Basket" and "Orders" to customers. Every page uses the existing loading, not-found,
limited and error states.

Payment methods shown: "Approves" (`tok_approve`), "Declines" (`tok_decline`), "Answers late"
(`tok_late`), "Never answers" (`tok_no_answer`).
