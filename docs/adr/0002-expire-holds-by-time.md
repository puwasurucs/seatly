# 2. Expire holds by checking the time

**Status:** Accepted

**Date:** 2026-12-31

## Context

A hold lasts 5 minutes, a global setting, and then its seats must become available again without the buyer doing anything. [ADR 1](0001-prevent-double-booking.md) claims a seat only if it is free, so "free" needs a definition that covers expired holds. One sale can create up to 10,000 holds within seconds of each other, so they also expire within seconds of each other.

## Options considered

**A. Cleanup job.** A background job finds expired holds and frees their seats. A seat's stored state is always the whole truth. Seats come back late, a stopped job leaves them stuck while the event looks sold out, and many holds expiring together cause a burst of updates during the sale.

**B. Check the time.** Each held seat stores when its hold expires, and counts as free once that time has passed. Seats come back exactly on time and nothing has to run. Every query about free seats must include the time check.

**C. Timer per hold.** A delayed message or an expiring cache entry frees the seats. Close to exact, but adds a component, and timers that fire late, twice or never need a backup.

## Decision

Use **B, check the time**, because seats become available on time with nothing extra to run, monitor or repair.

- A seat is free if nobody has it, or if it is held and its expiry time has passed. A booked seat has no expiry time.
- The expiry time is stored on the seat when the hold is made, so changing the global setting affects only new holds.
- The next buyer's claim overwrites an expired hold. Nothing else has to clear it.
- The database's clock sets and checks the expiry time, so differences between app copies do not matter.
- A hold that has expired cannot start a payment.
- The definition of "free" is written once, in the Seating component, and reused by every query.

## Consequences

**Good**

- No failure can leave expired seats stuck while the database is working.
- Holds that expire together cause no extra work.
- It adds one condition to the update from ADR 1 and no new component.

**Bad**

- A query that forgets the time check shows free seats as taken, which loses sales. It cannot sell a seat twice.
- The stored data alone is misleading: a seat can look held long after its hold expired. Anyone reading the database directly must know the rule.
- Nothing happens at the moment of expiry, so Seatly cannot react to it, for example by notifying people who are waiting. That would need a new decision.
- A seat map stored in a cache can show an expired seat as taken until the cache is refreshed.

## How we will check it

Tests with a controlled expiry time show that a seat cannot be claimed just before its hold expires and can be claimed just after. They also show that an expired hold cannot start a payment, and that two buyers claiming the same expired seat at once produce one winner.

## Depends on later decisions

- What happens when a payment starts in time but succeeds after the hold expires: ADR on payment flow.
