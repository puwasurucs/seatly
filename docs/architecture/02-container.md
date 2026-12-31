# Level 2: Containers

**Status:** Matches ADRs 1 to 12

The separately running parts of Seatly. The reasons for this structure are in the [ADRs](../adr/README.md).

```mermaid
flowchart TB
    organizer["<b>Organizer or admin</b><br/>[Person]"]
    buyer["<b>Buyer</b><br/>[Person]"]

    subgraph boundary["Seatly"]
        app["<b>Seatly app</b><br/>[Container: ASP.NET Core, Blazor]<br/>Web pages, booking rules<br/>and background work"]
        db[("<b>Database</b><br/>[Container: PostgreSQL 18]<br/>Events, seats, holds, bookings,<br/>payments and pending work")]
    end

    gateway["<b>Mock payment gateway</b><br/>[External system: ASP.NET Core]"]
    email["<b>Email provider</b><br/>[External system]"]

    organizer -->|"Signs in and publishes events<br/>[HTTPS]"| app
    buyer -->|"Browses, holds, pays and cancels<br/>[HTTPS]"| app
    app -->|"Reads and writes all state<br/>[PostgreSQL protocol over TLS]"| db
    app -->|"Requests payments and refunds,<br/>checks their status<br/>[JSON over HTTPS]"| gateway
    gateway -->|"Reports payment and refund results<br/>[Signed webhook, JSON over HTTPS]"| app
    app -->|"Sends emails<br/>[JSON over HTTPS]"| email
    email -->|"Delivers emails<br/>[SMTP]"| buyer
```

| Element | Why it exists |
|---|---|
| Seatly app | A modular monolith, see [ADR 6](../adr/0006-modular-monolith.md): one deployable for pages, booking rules and background work. It runs as at least two identical copies, because a single copy would make every restart an outage. |
| Database | PostgreSQL, see [ADR 3](../adr/0003-use-postgresql.md). The only place state is kept, so it alone decides who gets a seat. It also stores unfinished work, so no message broker is needed, see [ADR 4](../adr/0004-payment-flow-and-recovery.md), and the keys that let every copy read the same sign-in cookies, see [ADR 11](../adr/0011-sign-in-with-identity.md). If it is down, Seatly stops selling. |
| Mock payment gateway | Deployed separately, so that network failures between it and Seatly are real. |
| Email provider | Delivers mail that Seatly has already recorded as due. |

## User interface

The app serves Blazor pages with static server rendering. Interactive server rendering is ruled out, because it keeps a live connection open for each of the 50,000 people waiting for a popular on-sale. The cost is that a seat map does not update until the buyer refreshes it.

The seat map shows one block of rows at a time. A small script fills in which seats are free. The seat map and hold actions are plain HTTP endpoints, so load tests can call them directly.

## Load limits

Each copy of the app limits how many requests it handles at once, and answers "busy" to the rest. Seat maps, hold attempts, checkout, waits for the gateway and gateway webhooks each have their own limit. This stops one kind of request from blocking the others, but they still share the database's processors, so checkout can slow down under heavy load. There is no cache or waiting room until a load test shows the need, see [ADR 5](../adr/0005-handle-on-sale-spikes.md).

Holds are also limited per network address, and Seatly waits only a few seconds for the gateway, see [ADR 7](../adr/0007-protect-checkout-and-holds.md) and [ADR 9](../adr/0009-refine-checkout-and-hold-limits.md).
