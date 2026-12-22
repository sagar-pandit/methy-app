# Sign in and authorised request

Browser users. The driver client is not a browser: it signs in to Keycloak itself and sends its
token to the gateway. Decision: [ADR-002](../adr-002-identity-and-bff.md).

```mermaid
flowchart TD
  A["Browser calls a protected API"] --> B{"Valid session cookie?"}
  B -- No --> C["Gateway answers 401,<br/>app sends browser to gateway login"]
  C --> D["Gateway redirects to Keycloak<br/>(authorization code + PKCE)"]
  D --> E{"Credentials correct?"}
  E -- No --> D
  E -- Yes --> F["Keycloak redirects to gateway with a code"]
  F --> G["Gateway exchanges code for tokens,<br/>stores them in session Redis"]
  G --> H["Gateway sets HTTP-only, secure cookie"]
  H --> A
  B -- Yes --> I{"Access token expired?"}
  I -- Yes --> J{"Refresh succeeds?"}
  J -- No --> K["End session"] --> C
  J -- Yes --> L
  I -- No --> L{"State-changing request<br/>without valid CSRF token?"}
  L -- Yes --> M["403"]
  L -- No --> N["Gateway forwards request with JWT"]
  N --> O{"Service: JWT valid?"}
  O -- No --> P["401"]
  O -- Yes --> Q{"Caller owns this resource<br/>or works at this restaurant?"}
  Q -- No --> R["403"]
  Q -- Yes --> S["Handle request"]
```
