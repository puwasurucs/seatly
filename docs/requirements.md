# Requirements

**Status:** Approved 2026-12-28, last updated 2026-12-31

The project owner confirmed everything here. Traffic inputs marked "Estimate" are agreed planning values, not measurements. Any unconfirmed value is marked **ASSUMPTION**.

## Purpose

Seatly sells specific seats for events. It is a learning project about distributed systems and design trade-offs, so correctness under contention matters more than the number of features.

It is mainly used in Sri Lanka, and is also offered in Sweden. The pages are in English.

## Rules that must always hold

1. A seat never belongs to more than one active hold or confirmed booking at a time.
2. A booking is confirmed only after its payment succeeds.
3. A buyer is never charged twice for one booking, or refunded twice for one payment.
4. A buyer who has been charged ends up with either a confirmed booking or a full refund.

## Actors

| Actor | Role | Account |
|---|---|---|
| Organizer | Creates events | Yes |
| Admin | Creates events, and manages the events of every organizer | Yes |
| Buyer | Books and cancels seats | No, email only |
| Payment gateway (mock) | Takes payments, issues refunds, reports results | External system |
| Email provider | Delivers emails to buyers | External system |

## Functional requirements

### Events

- **F1.** An organizer or admin signs in to an account. The project owner creates the accounts. An organizer manages only their own events, and an admin manages all of them.
- **F2.** An organizer creates an event with a number of rows, seats per row and one price for all seats. The organizer also picks the country, Sri Lanka or Sweden, which decides the time zone and currency of what they enter. An event has at most 10,000 seats.
- **F3.** An event has a start time and an on-sale start time. Seats cannot be held before the on-sale start time, or once the event has started. A hold made just before the start can still be paid for.
- **F4.** After an event is published, its name can change until the event starts, and its start time until the sale opens. Nothing else can change, so the organizer checks the details before publishing.

### Booking

- **F5.** Anyone can browse events and see which seats are available.
- **F20.** A visitor chooses Sri Lanka or Sweden, and sees all times and prices for that country. One krona is always 30 rupees.
- **F6.** A buyer holds 1 to 4 exact seats of one event. The buyer gets all of the selected seats or none of them.
- **F7.** A hold lasts 5 minutes, then its seats are released automatically. The duration is one global setting.
- **F8.** Changing the hold duration affects only new holds.
- **F9.** The buyer enters a name and email address, checks them on a summary, then pays.
- **F10.** When payment succeeds, the booking is confirmed and the buyer is emailed a confirmation.
- **F18.** Only the browser that made a hold can view it or pay for it.
- **F19.** The number of active holds per network address is limited. The limit is a setting.

### Cancellation

- **F11.** A buyer can cancel a booking. The whole booking is cancelled, not individual seats.
- **F12.** The confirmation page and the confirmation email both contain a secret link to the booking. The link opens a page with a cancel button; opening it does not cancel anything.
- **F13.** Cancellation closes 24 hours before the event starts. A booking made later than that cannot be cancelled.
- **F14.** The refund is always the full amount.
- **F15.** The seats go back on sale immediately, without waiting for the refund. The refund is retried automatically for 24 hours, then handled by a person, and stays recorded as owed until it is paid. The buyer sees that it is pending.

### Mock payment gateway

- **F16.** Seatly treats the mock as an external system it does not control, so that a real gateway could replace it.
- **F17.** The mock can simulate a declined payment, a slow response, a timeout after the charge succeeded, and duplicate or late notifications. It resends a notification that Seatly has not acknowledged.

## Out of scope for v1

- Real payments
- Buyer accounts
- Cancelling an event, or changing more of it than F4 allows
- Standing tickets, several prices per event, and reusable venue layouts
- Partial refunds and cancelling part of a booking
- A purchase limit per person. The limit of 4 applies per hold and cannot be enforced per person without accounts.
- Releasing a hold before it expires
- Surviving the loss of a whole Azure region

## Non-functional requirements

| Area | Target |
|---|---|
| Latency | 95% of seat map loads and hold attempts complete within 1 second, including during the on-sale peak. The same applies to checkout requests, not counting time spent waiting for the gateway. |
| Availability | 99.9% per month, about 44 minutes of downtime. This is a design target: Azure runs only for short tests, so it is checked by causing failures, not by measuring a month. |
| Consistency | Hold, booking and cancellation decisions always use current data |
| Seat map freshness | The map may be slightly out of date, because the hold attempt makes the real decision. |
| Database failure | Seatly stops selling completely. Correctness comes before availability. |
| Durability | No confirmed booking is lost when a component fails. |
| Email | An email provider outage does not block or undo a booking. Emails are retried for 24 hours, then marked as failed. |

A monthly average can hide a badly timed outage: 44 minutes of downtime during an on-sale meets the target but ruins the sale.

## Traffic and capacity

### Inputs

| Input | Value | Source |
|---|---|---|
| Events on sale | 10 | Confirmed |
| Visitors on a normal day | 1,000 | Confirmed |
| Requests per normal visitor | 10 | Estimate |
| Seats in the largest event | 10,000 | Confirmed |
| People waiting for the most popular on-sale | 50,000 | Confirmed |
| Length of the rush | 30 seconds | Estimate |
| Seat map loads per person in the rush | 5 | Estimate |
| Hold attempts per person in the rush | 2 | Estimate |

### Estimates

| Measure | Calculation | Result |
|---|---|---|
| Normal traffic | 1,000 x 10 / 86,400 | about 0.12 requests/s |
| Peak seat map reads | 50,000 x 5 / 30 | about 8,333/s |
| Peak hold attempts | 50,000 x 2 / 30 | about 3,333/s |
| Hold attempts that can succeed | 10,000 / 100,000 | at most 10% |

The success rate assumes one seat per hold and no expired holds during the rush.

### What the estimates mean

- **Reading the seat map is the largest load.** At about 20 bytes per seat (**ASSUMPTION**), a full 10,000-seat map is about 200 KB. Sending it 8,333 times a second is about 1.7 GB/s, so the full map cannot be sent in that form on every load.
- **Rejections still dominate.** At least 90% of hold attempts fail, so rejection has to be cheap. Popular seats attract far more than the average of 10 attempts.
- **Successful work matters too.** One sale can produce up to 10,000 holds, payments and confirmation emails. If all holds are made within the 30 seconds, that is about 333 successful holds/s.
- **The peak is very sensitive to the length of the rush.** At 5 seconds it becomes 50,000 reads/s and 20,000 hold attempts/s.

## Open questions

- **Azure budget:** Azure is created only for short test runs and then deleted. No maximum amount is set, so each run needs a cost estimate and approval first.
- **Bots:** the limit per network address stops a simple script, but not an attacker with many addresses. A bot check is the next step if this becomes a problem, see [ADR 7](adr/0007-protect-checkout-and-holds.md).
