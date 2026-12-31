# 9. Refine the checkout and hold limits

**Status:** Accepted

**Date:** 2026-12-31

## Context

An independent review found four gaps in [ADR 7](0007-protect-checkout-and-holds.md):

- Payments waiting for the gateway still take places in the limit they share with cancellations. That limit is kept below the small number of database connections, so about 25 waiting payments per app copy could fill it.
- A home connection often controls 256 /64 networks. With 10 holds each, that is enough to hold a whole 10,000-seat event.
- ADR 7 removes the network address when a hold ends, but by ADR 2 nothing happens when a hold expires.
- A payment result arrives with only the payment key, so locking the hold first is not the obvious order.

This ADR replaces those details of ADR 7. The rest of ADR 7 still applies.

## Options considered

Only the first gap had several realistic answers.

**A. Separate limit for gateway waits.** A payment gives up its checkout place before it waits. The buyer usually still gets a quick answer.

**B. Let the worker send every charge.** Nothing waits in a web request. Every payment is delayed until the worker's next check, even when the gateway is fast.

## Decision

Use **A, a separate limit**, because it keeps payments quick when the gateway is healthy.

- After saving the pending payment, the request gives up its checkout place and database connection, then calls the gateway.
- Gateway waits have their own, higher limit. It is not tied to database connections, because a waiting request uses none.
- If that limit is full, the buyer sees "payment in progress" and the worker sends the charge, as ADR 4 already allows.
- An IPv6 address is counted by its /56 network instead of /64.
- The worker regularly deletes the network addresses of holds that have ended, so they are gone soon afterwards, not immediately. Holds still expire by time alone.
- When a payment result arrives, Seatly finds the hold from the payment without locking, locks the hold, then locks the payment and checks it again. Bookings coordinates this, so that the locking order in ADR 7 is kept.

## Consequences

**Good**

- A slow gateway no longer blocks cancellations or the start of new payments.
- One ordinary home connection counts as one address.

**Bad**

- One more limit to choose and test.
- Some providers give a customer a larger network than /56. That customer can still make many holds.
- Some providers give each customer less than a /56, so several customers can share one limit.
- Network addresses stay stored until the next cleanup.

## How we will check it

- With a gateway that takes 30 seconds to answer and more waiting payments than the checkout limit, cancellations still work.
- Holds from different /64 networks inside one /56 share one limit.
- After a hold expires and the cleanup has run, its network address is gone.
- A payment result and a second payment attempt for the same hold, at the same time, do not deadlock.
