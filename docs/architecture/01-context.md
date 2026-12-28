# Level 1: System context

**Status:** Draft until the Phase 3 ADRs are accepted

Who uses Seatly, and which external systems it depends on.

```mermaid
flowchart TB
    organizer["<b>Organizer</b><br/>[Person]<br/>Creates events"]
    buyer["<b>Buyer</b><br/>[Person]<br/>Books and cancels seats"]

    subgraph boundary["Seatly"]
        seatly["<b>Seatly</b><br/>[Software system]<br/>Sells specific seats for events"]
    end

    gateway["<b>Mock payment gateway</b><br/>[External system]<br/>Takes payments and issues refunds"]
    email["<b>Email provider</b><br/>[External system]<br/>Delivers emails"]

    organizer -->|"Signs in and publishes events<br/>[HTTPS]"| seatly
    buyer -->|"Browses, holds, pays and cancels<br/>[HTTPS]"| seatly
    seatly -->|"Requests payments and refunds,<br/>checks their status<br/>[JSON over HTTPS]"| gateway
    gateway -->|"Reports payment and refund results<br/>[Webhook, JSON over HTTPS]"| seatly
    seatly -->|"Sends confirmation and refund emails<br/>[JSON over HTTPS]"| email
    email -->|"Delivers emails<br/>[SMTP]"| buyer
```

| Element | Description |
|---|---|
| Organizer | Has an account. Creates and publishes events, but cannot edit or cancel them in v1. |
| Buyer | Has no account. Identified by an email address and, for an existing booking, a secret link. |
| Seatly | Owns events, seats, holds, bookings and the record of every payment and refund. |
| Mock payment gateway | We build it, but Seatly treats it as a system it does not control. It can decline, respond slowly, time out after charging, and send duplicate or late results. |
| Email provider | An outage delays emails but never blocks a booking. The product is not chosen. |
