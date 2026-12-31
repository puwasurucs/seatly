# 7. Protect checkout and holds against slow gateways and abuse

**Status:** Accepted

**Date:** 2026-12-31

## Context

The [design review](../design-review.md) found five gaps in the accepted ADRs:

- A slow gateway can use up the checkout limit from ADR 5, which also blocks the webhooks that report finished payments (issue 1).
- One script can hold every seat without paying, at about 8 requests per second (issue 2).
- Nothing proves that a request comes from the person who made the hold (issue 4).
- A payment can succeed after another payment has already confirmed the same hold (issue 5).
- Confirming, cancelling and holding can deadlock (issue 12).

This ADR adds to ADRs 1, 4 and 5. It does not replace them.

## Options considered

Only the script that holds every seat had several realistic answers.

**A. Limit per network address.** Nothing new to run, and invisible to most buyers. Buyers who share an address, such as an office or a mobile network, also share the limit. An attacker with many addresses gets around it.

**B. Bot check when creating a hold.** Works better against many addresses. Adds an external service to the busiest moment, and an extra step for every buyer.

**C. Confirm the email address before holding.** Ties a hold to a real mailbox. Too slow when seats sell in seconds, and mailboxes are easy to create.

## Decision

Use **A, a limit per network address**, because it stops the simple script without a new component. Option B is the next step if it is not enough.

### Limits on holds

- An address can have at most 10 active holds, counted in the database so that all app copies share the count.
- Each app copy also limits hold attempts per address. The number comes from load tests.
- Both limits are settings, because load tests send all their traffic from a few addresses.
- An IPv6 address is counted by its /64 network, because one user usually controls all of it.
- The address is taken only from the hosting platform's own proxy. A header sent by the client can be forged.
- The address is stored only while the hold is active or being paid for, because it is personal data.

### Slow gateway

- Webhooks get their own limit, separate from payments and cancellations. All limits together still stay below the copy's number of database connections.
- Seatly waits at most 3 seconds for any answer from the gateway. After that the payment is unknown, the buyer sees "payment in progress", and the worker finds the result as described in ADR 4.
- A webhook refused as "busy" is not lost, because the gateway sends it again.

### Proof of ownership

- Creating a hold gives the browser a long random secret in a secure cookie that scripts cannot read. Every later step for that hold requires it. The database stores only a hash of it.
- The secret in a booking link is calculated from the booking number and a key kept outside the database. The confirmation page and the email worker can both create the link, and a leaked database does not reveal it.
- Secrets are never written to logs.

### Payments that do not confirm a booking

A successful payment that did not confirm a booking is always refunded, whatever the reason. A repeated result for a payment that did confirm one, or that already has a refund, changes nothing.

### Locking order

- Every transaction locks rows in the same order: hold, payment, booking, then seats in seat order. It skips the kinds it does not need.
- If the database still reports a deadlock, the whole transaction is tried once more.

## Consequences

**Good**

- With 33 payments per second, a slow gateway keeps about 100 requests waiting instead of 1,000, and results still get through.
- Blocking a 10,000-seat event takes at least 250 addresses instead of one.
- Guessing a hold or booking number is not enough to see or change it.
- No new component.

**Bad**

- The limit can turn away real buyers on a shared address, such as a mobile network, during a busy sale.
- An attacker who rents many addresses can still block a sale.
- The count can be passed slightly when many holds arrive at once, because a strict count would make those requests wait for each other.
- Counting active holds adds a small query to every hold attempt.
- A buyer who clears cookies or changes browser loses the hold and must wait for it to expire.
- If the key for booking links leaks, every link can be forged. Replacing the key breaks all links already sent.
- More buyers see "payment in progress" instead of an immediate answer.
- The locking order is a convention. Nothing in the database enforces it.

## How we will check it

- With a gateway that takes 30 seconds to answer, webhooks and cancellations still work.
- One address cannot get much beyond its limit of active holds, even with many requests at once.
- Requests with a missing or wrong secret are refused.
- A late success for a payment first reported as declined is refunded when another payment has confirmed the booking.
- A test that holds, confirms and cancels the same seats at the same time shows no failed requests caused by deadlocks.
