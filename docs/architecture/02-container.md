# Level 2: Containers

**Status:** Draft until the Phase 3 ADRs are accepted

The separately running parts of Seatly. This is the simplest set that could meet the requirements, used as a starting point for the ADRs to challenge.

```mermaid
flowchart TB
    organizer["<b>Organizer</b><br/>[Person]"]
    buyer["<b>Buyer</b><br/>[Person]"]

    subgraph boundary["Seatly"]
        app["<b>Seatly app</b><br/>[Container: ASP.NET Core, Blazor]<br/>Web pages, booking rules<br/>and background work"]
        db[("<b>Database</b><br/>[Container: product not chosen]<br/>Events, seats, holds, bookings,<br/>payments and pending work")]
    end

    gateway["<b>Mock payment gateway</b><br/>[External system: ASP.NET Core]"]
    email["<b>Email provider</b><br/>[External system]"]

    organizer -->|"Signs in and publishes events<br/>[HTTPS]"| app
    buyer -->|"Browses, holds, pays and cancels<br/>[HTTPS]"| app
    app -->|"Reads and writes all state<br/>[Database protocol over TLS]"| db
    app -->|"Requests payments and refunds,<br/>checks their status<br/>[JSON over HTTPS]"| gateway
    gateway -->|"Reports payment and refund results<br/>[Webhook, JSON over HTTPS]"| app
    app -->|"Sends emails<br/>[JSON over HTTPS]"| email
    email -->|"Delivers emails<br/>[SMTP]"| buyer
```

| Element | Why it exists |
|---|---|
| Seatly app | One deployable for pages, booking rules and background work. It runs as at least two identical copies, because a single copy would make every restart an outage. |
| Database | The only place state is kept, so it alone decides who gets a seat. If it is down, Seatly stops selling. |
| Mock payment gateway | Deployed separately, so that network failures between it and Seatly are real. |
| Email provider | Delivers mail that Seatly has already recorded as due. |

## User interface

The app serves Blazor pages with static server rendering. Interactive server rendering is ruled out, because it keeps a live connection open for each of the 50,000 people waiting for a popular on-sale. The cost is that a seat map does not update until the buyer refreshes it.

The seat map and hold actions are also plain HTTP endpoints, so load tests can call them directly.

## Choices this draft assumes

| ASSUMPTION | Settled by |
|---|---|
| Static pages are enough to pick from 10,000 seats, for example by showing a range of rows at a time | ADR on on-sale spikes |
| One app instead of several services | ADR on architecture style |
| One database for all state | ADR on the primary database |
| Seatly calls the gateway directly, and results arrive by webhook | ADR on payment flow |
| Pending work is stored in the database, with no message broker | ADR on payment flow |
| No cache and no waiting room | ADR on on-sale spikes |
