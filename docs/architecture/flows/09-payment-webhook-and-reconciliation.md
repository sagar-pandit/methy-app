# Payment webhook and reconciliation

Two ways Payment learns a result it missed. Both use the same update path. A processed webhook is
answered with `200`.

```mermaid
flowchart TD
  A["Provider calls the webhook<br/>through the gateway"] --> B{"Signature valid?"}
  B -- No --> C["401"]
  B -- Yes --> D{"Event already processed?"}
  D -- Yes --> E["200, do nothing"]
  D -- No --> F{"Payment known?"}
  F -- No --> G["Log and alert"]
  F -- Yes --> U

  H["Scheduled reconciliation job"] --> I["Find payments stuck in an unknown state"]
  I --> J["Ask the provider for the status"]
  J --> K{"Provider has a result?"}
  K -- "Still processing" --> L["Check again later"]
  K -- "Never received it" --> M{"Is it an authorisation for<br/>a cancelled order?"}
  M -- No --> N["Send the same operation again<br/>with the same key"] --> J
  M -- Yes --> O["Mark as not charged"]
  K -- Yes --> U

  U{"Does the result move<br/>the payment forward?"}
  U -- No --> V["Ignore it<br/>(a webhook still gets 200)"]
  U -- Yes --> P["One transaction: update payment,<br/>record event, write outbox result"]
  P --> Q{"Money held or taken for<br/>a cancelled order?"}
  Q -- Yes --> R["Void or refund"]
  Q -- No --> S["Ordering receives the result"]
```
