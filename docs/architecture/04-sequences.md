# Sequence diagrams

**Status:** Draft until the Phase 3 ADRs are accepted

"One transaction" means that all of the changes are saved together or none are.

## 1. Successful booking

```mermaid
sequenceDiagram
    autonumber
    actor Buyer
    participant App as Seatly app
    participant DB as Database
    participant Gateway as Mock payment gateway
    participant Email as Email provider

    Buyer->>App: Hold seats A1 and A2
    App->>DB: Claim both seats with an expiry time (one transaction)
    DB-->>App: Both claimed
    App-->>Buyer: Held for 5 minutes

    Buyer->>App: Submit name and email, then pay
    App->>DB: Check the hold is active, record a pending payment
    DB-->>App: Saved
    App->>Gateway: Charge, with a unique payment key
    Gateway-->>App: Accepted, result to follow
    App-->>Buyer: Payment in progress

    Gateway->>App: Webhook: payment succeeded
    App->>DB: If the hold is still active: confirm booking, assign seats, record email as due (one transaction)
    DB-->>App: Saved
    App-->>Gateway: Received

    Buyer->>App: Check booking status
    App-->>Buyer: Confirmed

    Note over App,Email: Background work, retried until it succeeds
    App->>DB: Find due emails
    DB-->>App: Confirmation email
    App->>Email: Send confirmation with secret link
    Email-->>App: Accepted
    App->>DB: Mark email as sent
```

- A repeated webhook finds the payment already processed and changes nothing.
- If the webhook never arrives, the background worker asks the gateway for the result.
- An email can be sent twice if the app stops between sending it and marking it as sent. That is harmless, unlike a duplicate charge.

## 2. Two users choose the same seat

Buyer 1 wants A1 and A2. Buyer 2 wants A2 and A3. Both seat maps show all three as available.

```mermaid
sequenceDiagram
    autonumber
    actor B1 as Buyer 1
    actor B2 as Buyer 2
    participant App as Seatly app
    participant DB as Database

    par At the same moment
        B1->>App: Hold A1 and A2
    and
        B2->>App: Hold A2 and A3
    end

    App->>DB: Claim A1 and A2 for buyer 1 (one transaction)
    App->>DB: Claim A2 and A3 for buyer 2 (one transaction)
    Note over DB: Both need A2, so the database lets only one succeed

    DB-->>App: Buyer 1: both claimed
    App-->>B1: Held for 5 minutes
    DB-->>App: Buyer 2: A2 is taken, nothing claimed
    App-->>B2: Not available, here is the current seat map

    Note over B2,DB: A3 stays available, because a hold is all or none
```

The two requests may reach different copies of the app, so the app cannot decide the winner by itself. The database decides through conditional updates, see [ADR 1](../adr/0001-prevent-double-booking.md).

## 3. Payment succeeds after the hold has expired

```mermaid
sequenceDiagram
    autonumber
    actor B1 as Buyer 1
    actor B2 as Buyer 2
    participant App as Seatly app
    participant DB as Database
    participant Gateway as Mock payment gateway
    participant Email as Email provider

    B1->>App: Pay, 10 seconds before the hold expires
    App->>DB: Check the hold is active, record a pending payment
    App->>Gateway: Charge, with a unique payment key
    Note over Gateway: Responds slowly
    Note over DB: The hold expires and A1 becomes available

    B2->>App: Hold A1
    App->>DB: Claim A1 for buyer 2
    DB-->>App: Claimed
    App-->>B2: Held for 5 minutes

    Gateway->>App: Webhook: buyer 1's payment succeeded
    App->>DB: Hold has expired: record payment, refund owed and email due (one transaction)
    DB-->>App: Saved
    App-->>Gateway: Received
    B1->>App: Check booking status
    App-->>B1: Not booked, refund pending

    Note over App,Email: Background work, retried until it succeeds
    App->>Gateway: Refund, with a unique refund key
    Gateway-->>App: Refunded
    App->>DB: Mark refund as complete
    App->>Email: Tell buyer 1 about the refund
```

**ASSUMPTION:** a late payment is always refunded, even if the seat is still free. The payment ADR will compare this with confirming the booking when the seat is free, and with extending the hold while a payment is in progress.
