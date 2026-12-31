# Design review

**Status:** Decided

**Date:** 2026-12-31

A sceptical review of the [requirements](requirements.md), [ADRs](adr/README.md) and [diagrams](architecture/). It is a paper review: nothing has been built or measured.

**Severity:** High means the design fails its goals in a likely situation. Medium means real harm in a less likely one, or a gap that is costly to fix later. Low means limited harm.

## Summary

The core rule holds: this review found no way for a seat to be sold twice, if the ADRs are followed. The weak points are around it: a slow gateway can stop checkout, and one script can block a whole sale without paying.

| # | Issue | Severity | Suggested action | Decision |
|---|---|---|---|---|
| 1 | A slow gateway blocks checkout and its own results | High | Fix now | Fix: ADRs 7 and 9 |
| 2 | One script can hold every seat for free | High | Fix now | Fix: ADRs 7 and 9, F19 |
| 3 | The largest sale probably exceeds one database | High | Measure in load tests | Measure in load tests |
| 4 | Nothing proves who owns a hold | Medium | Fix now | Fix: ADR 7, F18 |
| 5 | A payment can succeed for a hold that is already used | Medium | Fix now | Fix: ADR 7 |
| 6 | A mistyped or failed email leaves the buyer with nothing | Medium | Fix now | Fix: F9, F12 |
| 7 | Load tests could email real people or leave costly resources running | Medium | Fix before the first test | Before the first Azure test |
| 8 | A short database outage refunds everyone who is paying | Medium | Accept for v1 | Accepted |
| 9 | Restoring a backup forgets recent payments | Medium | Accept for v1 | Accepted, region loss is out of scope |
| 10 | Extra app copies cannot start fast enough for a sale | Medium | Plan before the first test | Before the first Azure test |
| 11 | There is no rule for when sales end | Low | Fix now | Fix: F3 |
| 12 | Confirm, cancel and hold can deadlock | Low | Fix now | Fix: ADR 7 |
| 13 | Refunds can wait behind thousands of emails | Low | Fix while building | While building the worker |
| 14 | A buyer cannot release a hold | Low | Accept for v1 | Accepted, out of scope |
| 15 | Open organizer sign-up and no rule for deleting personal data | Low | Accept for v1 | Accepted, test data only |
| 16 | The documents disagree in four places | Low | Fix now | Fix: requirements and diagrams |

## High

### 1. A slow gateway blocks checkout and its own results

ADR 5 gives payments, webhooks and cancellations one shared limit per app copy. If the gateway takes 30 seconds to answer, each payment occupies a place for 30 seconds. A sold-out sale averages about 33 payments per second (10,000 in 5 minutes), so about 1,000 would be waiting at once.

**Impact:** checkout answers "busy". So do the webhooks that report finished payments, because they share the limit. Holds then expire and buyers who paid are refunded. A slow gateway becomes a full checkout outage.

**Fix:** give webhooks their own limit. Stop waiting for the gateway after a few seconds, treat the payment as unknown, and let the worker find the result, as ADR 4 already allows.

### 2. One script can hold every seat for free

A hold costs nothing and needs no account. Holding 10,000 seats takes 2,500 holds of 4 seats every 5 minutes, about 8 requests per second from one computer.

**Impact:** an event looks sold out for as long as the script runs, and nobody can buy. The load limits do not help, because 8 requests per second is normal traffic.

**Fix:** limit the number of active holds and hold attempts per network address. This stops a simple script, but not an attacker with many addresses, and it can affect buyers who share an address. A bot check when creating a hold is the next step.

### 3. The largest sale probably exceeds one database

ADR 5 expects the first version to miss the seat map target. If one map query uses 3 ms of processor time (**ASSUMPTION**), 8,333 per second need about 25 processor cores for maps alone. The database priced in ADR 3 has 8.

ADR 5 also says that separate connection limits protect checkout. That is only partly true: connections are separate, but all queries share the same processors, so too many map queries still slow down payments.

**Impact:** many buyers get "busy", and checkout slows down during the largest sale.

**Fix:** none on paper, because the decision to measure first stands. Set the seat map limit low enough to leave the database spare capacity, and add the in-app cache if the load test fails.

## Medium

### 4. Nothing proves who owns a hold

Buyers have no account, and the design does not say how Seatly knows that a request belongs to the person who made the hold.

**Impact:** if hold or booking numbers can be guessed, someone could view another buyer's name and email, or interfere with their checkout.

**Fix:** give each hold a long random secret, kept in a secure browser cookie and required for every later step. Store only a hash of it. The cancellation link's secret cannot be stored as a hash, because the email is sent later and needs the original, so calculate it from a key kept outside the database.

### 5. A payment can succeed for a hold that is already used

ADR 4 covers success while the hold is active and after it has expired. It does not cover a hold that was already confirmed by another payment. That can happen if the gateway first reports a payment as declined, the buyer pays again, and a success for the first payment arrives later.

**Impact:** the buyer is charged twice and only one charge is used. This breaks rule 3.

**Fix:** one general rule: a successful payment that does not confirm a booking is always refunded, whatever the reason.

### 6. A mistyped or failed email leaves the buyer with nothing

The email is the only place the buyer gets the link to their booking.

**Impact:** one wrong letter means no confirmation and no way to cancel, and may send the link to a stranger.

**Fix:** show the same link on the confirmation page, and ask the buyer to check their email address before paying.

### 7. Load tests could email real people or leave costly resources running

A full test creates up to 10,000 bookings, each with an email. ADR 3's database costs about $550 per month if it is forgotten, before the app and load generator.

**Impact:** unwanted emails, a blocked email account, or an unexpected bill.

**Fix:** use a fake email provider in every test. Before the first Azure test, set a budget alert and make one command that deletes everything, and confirm the deletion after each run.

### 8. A short database outage refunds everyone who is paying

Hold times keep running while the database is down. After an outage longer than 5 minutes, every hold has expired, so every payment in progress is refunded.

**Impact:** during a sale, many buyers lose their seats through no fault of their own. The rules still hold, because the worker finds the payments afterwards.

**Fix:** a standby server shortens most outages to a minute or two. Accept this for v1, where Azure runs only for tests. The mock must also resend webhooks that were not acknowledged.

### 9. Restoring a backup forgets recent payments

A region outage or data loss would mean restoring a backup. Bookings and payments made after the backup point would be missing, while the gateway still has the money.

**Impact:** buyers are charged with no booking and no refund, and Seatly does not know. Seats from those bookings could be sold again.

**Fix:** before reopening after a restore, compare the gateway's payment list with the database. State in the requirements that surviving a region outage is out of scope for v1.

### 10. Extra app copies cannot start fast enough for a sale

The peak lasts about 30 seconds, which is likely to be over before automatic scaling has added capacity. Refused buyers also retry: 50,000 people retrying about every 5 seconds is 10,000 requests per second, just to be told "busy".

**Impact:** the app itself can be overwhelmed before the database is.

**Fix:** on-sale times are known in advance, so start enough copies before the sale. Find the right number in load tests.

## Low

### 11. There is no rule for when sales end

Nothing stops a buyer from booking after the event has started. **Fix:** no new holds from the event's start time.

### 12. Confirm, cancel and hold can deadlock

ADR 1 fixes the seat order for claims only. Confirming and cancelling also lock seats, bookings and payments. PostgreSQL ends one of the blocked transactions, so data stays correct, but a buyer may see an error. **Fix:** use one locking order everywhere and retry once after a deadlock.

### 13. Refunds can wait behind thousands of emails

All pending work shares one outbox. **Fix:** process payment checks and refunds before emails, or give each type its own share of the worker.

### 14. A buyer cannot release a hold

Someone who changes their mind blocks the seats until the hold expires. The harm is limited to 5 minutes. If added later, a hold with a pending payment must not be releasable.

### 15. Open organizer sign-up and no rule for deleting personal data

It is not stated who may become an organizer, or how long names and email addresses are kept. This is acceptable while Seatly holds only test data. It must be settled before any real use.

### 16. The documents disagree in four places

| Where | Problem | Fix |
|---|---|---|
| Requirements, Email row | Says emails are sent later; ADR 4 gives up after 24 hours | Mention the limit |
| Requirements, Latency row | Has no target for checkout, but ADR 5 requires checkout to "meet its target" | Add a checkout target |
| Requirements, Availability row | 99.9% per month cannot be measured, because Azure runs only for short tests | Call it a design target, tested by causing failures |
| Container and component diagrams | Show webhooks without saying that they are signed | Add "signed" |

Outside `docs/`: `README.md` does not mention cancellation, and `AGENTS.md` still says that the architecture is not decided.

## Checked and found sound

| Attack | Why it holds |
|---|---|
| Two buyers claim the same seat at once | The second update waits, checks again, and finds the seat taken |
| Overlapping selections in a different order | Seats are always claimed in the same order |
| A payment is confirmed at the moment the hold expires | Both changes are conditional on the same seat row, so only one succeeds |
| The same webhook arrives twice, or together with a worker check | The result is applied only once |
| The app crashes between any two payment steps | The pending payment or outbox entry is already saved |
| Two workers send the same refund | Both use the same key, so the gateway refunds once |
| A buyer double-clicks "Pay" or "Cancel" | One pending payment per hold, and one refund per payment |
| App copies disagree about the time | Only the database's clock is used |

## How the fixes are recorded

The project owner accepted all suggested actions on 2026-12-31. The issue descriptions above show the design as it was before the fixes.

- Accepted ADRs are not rewritten. Issues 1, 2, 4, 5 and 12 are in [ADR 7](adr/0007-protect-checkout-and-holds.md), which adds to ADRs 1, 4 and 5.
- A second, independent review found gaps in ADRs 6 and 7. The answers are in [ADR 8](adr/0008-share-event-data-with-seating.md) and [ADR 9](adr/0009-refine-checkout-and-hold-limits.md).
- Issues 6, 11 and 16 are changes to the requirements and diagrams.
- Issues 3, 7, 10 and 13 stay open until the stage named in the table.
