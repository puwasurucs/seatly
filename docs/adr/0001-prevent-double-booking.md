# 1. Prevent double booking with conditional updates

**Status:** Accepted

**Date:** 2026-12-28

## Context

A seat must never belong to more than one active hold or confirmed booking. At the on-sale peak we expect about 667 hold attempts per second for 100 seats, and at least 99.5% must be rejected. A hold covers 1 to 4 seats, all or none. Requests reach several copies of the app, so only the database can decide who gets a seat.

## Options considered

**A. Lock, then write.** Lock the seat rows, check them, then claim them. Easy to reason about and allows complex rules. Locks are held while the app and database talk back and forth, so losers queue and use up database connections. It would need an unlocked check first, a fixed lock order, and immediate rejection when a seat is locked.

**B. Conditional update.** Claim a seat only if it is still free, and undo everything if any seat was not. Locks are brief. Safety depends on every update including the condition.

**C. Unique constraint.** Insert one row per claimed seat and let the database reject duplicates. Protects even against buggy code. An expired hold's row blocks its seat until something removes it, and rejections arrive as errors.

## Decision

Use **B, conditional update**, because it is simpler than A for the rules we have and holds locks for less time.

- Each seat is one row that records who has it, so it can have only one owner.
- A hold claims its seats in one transaction, one conditional update per seat, always in the same seat order. The updates are sent to the database together to avoid extra round trips.
- If any seat was not free, the whole transaction is undone and the buyer is told the seats are not available.
- Every other change of ownership is conditional too. For example, a payment confirms a seat only if that buyer's hold still has it.
- Only the Seating component may change who owns a seat.
- No call to the payment gateway or email provider happens inside the transaction.

## Consequences

**Good**

- The database settles every conflict, whichever copy of the app receives the request.
- Buyers with overlapping selections cannot deadlock on seats, because seats are always claimed in the same order.
- It needs no extra component.

**Bad**

- The rule is enforced by our queries, not by the database. An update that omits the condition could take a seat from its owner. Limiting ownership changes to Seating reduces this risk but does not remove it.
- Requests for the same seat still queue briefly. If load tests show this matters, add an unlocked check that rejects taken seats first.
- A buyer who loses one seat loses the whole selection and must choose again.
- A future rule that compares many seats, such as "do not leave a single empty seat", would not fit in a conditional update and would need a new decision.

## How we will check it

A load test sends many overlapping 1 to 4 seat holds at the same time through several copies of the app. Afterwards, no seat may have been granted to two buyers at once, and no hold may have only part of its seats.

## Depends on later decisions

- What "free" means for an expired hold: ADR on seat holds.
- The exact locking behaviour and isolation level: ADR on the primary database.
