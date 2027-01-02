# Level 3: Components of the Seatly app

**Status:** Matches ADRs 1 to 12

The Seatly app is the only container shown at this level, because it handles booking. Events, Seating, Bookings and Payments are the modules from [ADR 6](../adr/0006-modular-monolith.md). Each one changes only its own tables, and modules use each other only through public interfaces.

```mermaid
flowchart TB
    organizer["<b>Organizer or admin</b><br/>[Person]"]
    buyer["<b>Buyer</b><br/>[Person]"]

    subgraph app["Seatly app"]
        events["<b>Events</b><br/>[Component]<br/>Organizer sign-in, publishing<br/>and event listing"]
        seating["<b>Seating</b><br/>[Component]<br/>Seat map, holds and<br/>seat ownership"]
        bookings["<b>Bookings</b><br/>[Component]<br/>Checkout, confirmation<br/>and cancellation"]
        payments["<b>Payments</b><br/>[Component]<br/>Charges, refunds<br/>and their results"]
        worker["<b>Background worker</b><br/>[Component]<br/>Emails, retries and<br/>payment checks"]
    end

    db[("<b>Database</b><br/>[Container: PostgreSQL 18]")]
    gateway["<b>Mock payment gateway</b><br/>[External system]"]
    email["<b>Email provider</b><br/>[External system]"]

    organizer -->|"Signs in and publishes events<br/>[HTTPS]"| events
    buyer -->|"Browses events<br/>[HTTPS]"| events
    buyer -->|"Views the seat map and holds seats<br/>[HTTPS]"| seating
    buyer -->|"Checks out and cancels<br/>[HTTPS]"| bookings

    events -->|"Creates an event's seats, passes on<br/>its name, sale times and price<br/>[In-process call]"| seating
    bookings -->|"Checks holds, assigns and frees<br/>seats, gets event details<br/>[In-process call]"| seating
    bookings -->|"Starts charges and refunds<br/>[In-process call]"| payments
    payments -->|"Reports payment results<br/>[In-process call]"| bookings
    worker -->|"Retries refunds and<br/>checks unresolved payments<br/>[In-process call]"| payments

    worker -->|"Sends pending charges, gets email<br/>details and booking link<br/>[In-process call]"| bookings
    worker -->|"Deletes network addresses<br/>of ended holds<br/>[In-process call]"| seating

    gateway -->|"Reports results<br/>[Signed webhook, JSON over HTTPS]"| payments
    payments -->|"Requests charges and refunds,<br/>checks their status<br/>[JSON over HTTPS]"| gateway
    worker -->|"Sends due emails<br/>[JSON over HTTPS]"| email

    events -->|"Events and accounts<br/>[PostgreSQL protocol over TLS]"| db
    seating -->|"Seats and holds<br/>[PostgreSQL protocol over TLS]"| db
    bookings -->|"Bookings and due emails<br/>[PostgreSQL protocol over TLS]"| db
    payments -->|"Payments and refunds<br/>[PostgreSQL protocol over TLS]"| db
    worker -->|"Finds pending work<br/>[PostgreSQL protocol over TLS]"| db
```

| Component | Description |
|---|---|
| Events | Signs organizers and admins in, and checks who may manage an event, see [ADR 11](../adr/0011-sign-in-with-identity.md). Creates events and their seats, and lets only the name and start time change after publishing, see [ADR 13](../adr/0013-edit-published-events.md). Gives Seating a copy of the name, country, sale times and price, see [ADR 8](../adr/0008-share-event-data-with-seating.md) and [ADR 12](../adr/0012-show-times-and-prices-by-country.md). |
| Seating | The only component that changes who owns a seat, so the "never sold twice" rule lives in one place. Also checks that the event is on sale, checks who owns a hold, and limits holds per network address, see [ADR 7](../adr/0007-protect-checkout-and-holds.md). |
| Bookings | Moves a booking through payment, confirmation and cancellation. Sends or resends a charge only after Seating confirms that the hold is active and not already used. If it is not, the payment is closed. The only component that creates the secret booking link. |
| Payments | The only component that talks to the gateway. Reports results through an interface that Bookings implements, so it does not depend on Bookings. Ignores duplicate results, refunds every success that does not confirm a booking, and gives every charge and refund a unique key. |
| Background worker | Runs in every copy of the app. Processes the shared outbox and does work that must survive a restart: sending emails, sending pending charges through Bookings, retrying refunds, and asking the gateway about payments whose result never arrived. Also asks Seating to delete the network addresses of ended holds. |

Holds expire by checking the time, so the worker plays no part in the expiry itself, see [ADR 2](../adr/0002-expire-holds-by-time.md).
