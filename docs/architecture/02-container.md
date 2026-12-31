# Level 2: Containers

**Status:** Draft until the Phase 3 ADRs are accepted

The separately running parts of Seatly. This is the simplest set that could meet the requirements, used as a starting point for the ADRs to challenge.

```mermaid
flowchart TB
    organizer["<b>Organizer</b><br/>[Person]"]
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
    gateway -->|"Reports payment and refund results<br/>[Webhook, JSON over HTTPS]"| app
    app -->|"Sends emails<br/>[JSON over HTTPS]"| email
    email -->|"Delivers emails<br/>[SMTP]"| buyer
```

| Element | Why it exists |
|---|---|
| Seatly app | One deployable for pages, booking rules and background work. It runs as at least two identical copies, because a single copy would make every restart an outage. |
| Database | PostgreSQL, see [ADR 3](../adr/0003-use-postgresql.md). The only place state is kept, so it alone decides who gets a seat. It also stores unfinished work, so no message broker is needed, see [ADR 4](../adr/0004-payment-flow-and-recovery.md). If it is down, Seatly stops selling. |
| Mock payment gateway | Deployed separately, so that network failures between it and Seatly are real. |
| Email provider | Delivers mail that Seatly has already recorded as due. |

## User interface

The app serves Blazor pages with static server rendering. Interactive server rendering is ruled out, because it keeps a live connection open for each of the 50,000 people waiting for a popular on-sale. The cost is that a seat map does not update until the buyer refreshes it.

The seat map shows one block of rows at a time. A small script fills in which seats are free. The seat map and hold actions are plain HTTP endpoints, so load tests can call them directly.

## Load limits

Each copy of the app limits how many seat map, hold and checkout requests it handles at once, and answers "busy" to the rest. Checkout has its own share, so buyers who hold seats can still pay. There is no cache or waiting room until a load test shows the need, see [ADR 5](../adr/0005-handle-on-sale-spikes.md).

## Choices this draft assumes

| ASSUMPTION | Settled by |
|---|---|
| One app instead of several services | ADR on architecture style |
