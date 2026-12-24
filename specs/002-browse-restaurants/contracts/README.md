# Contracts: Browse Restaurants and Menus

These are the proposed contracts. The first implementation step copies them over the files with the same names in `api/`, which is then the only current version.

| File                                                             | Change                                                             |
| ---------------------------------------------------------------- | ------------------------------------------------------------------ |
| [catalog-service.openapi.yml](./catalog-service.openapi.yml)     | Adds the two restaurant endpoints and `/health/ready`. 0.1 to 0.2. |
| [gateway.openapi.yml](./gateway.openapi.yml)                     | Same endpoints, plus 429, 502 and 504 responses. 0.1 to 0.2.       |

The app uses only the gateway contract. Nothing existing is removed, so the change is not breaking. No messages are added, so there is no AsyncAPI file.

## App pages

| Address                 | Shows                                                                  |
| ----------------------- | ---------------------------------------------------------------------- |
| `/restaurants?page=2`   | One page of 20 restaurants. Without `page`, the first page.            |
| `/restaurants/{id}`     | One restaurant with its details and menu                               |

Both pages show the states listed in [research.md](../research.md#11-app-data-and-states). Status, availability and the vegetarian mark are always written in text.
