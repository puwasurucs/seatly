# 4. Refund late payments and finish work through an outbox

**Status:** Accepted

**Date:** 2026-12-31

## Context

Seatly's database and the payment gateway cannot be updated in one step, and the app can crash at any point between them. The gateway can decline, respond slowly, time out after charging, and send duplicate or late results. A buyer who has been charged must end up with a confirmed booking or a full refund, and must never be charged or refunded twice.

## Options considered

### When a payment succeeds after the hold has expired

**A. Always refund.** One rule and one outcome. A buyer can lose seats nobody else wanted.

**B. Confirm if the seats are still free, otherwise refund.** Fewer refunds, but two outcomes to build and test. Helps least in a busy sale.

**C. Extend the hold once when payment starts.** Prevents most late payments. Ties up seats for longer and still needs a rule for payments later than that.

### How work outside the database gets finished

**D. Call directly and retry in memory.** Least code, but a crash loses the retries, and with them a refund that is owed.

**E. Outbox.** Save the pending work in the same transaction as the change that caused it, and let a background worker finish it. No new component. Work can be done twice after a crash.

**F. Message broker.** Built-in retries and high volume. Saving to the database and sending a message are separate steps, so it needs an outbox as well to be safe.

## Decision

Use **A, always refund**, because it is the simplest rule that keeps the promise to the buyer. Use **E, an outbox in PostgreSQL**, because it survives crashes without adding a component.

### Payment

1. In one transaction, check that the hold is active and save a pending payment with a unique key. A hold can have only one pending payment.
2. After that transaction, ask the gateway to charge, using the key.
3. When the result arrives, record it and its consequence in one transaction:
   - Succeeded, hold active: confirm the booking, assign the seats, and record the email as due.
   - Succeeded, hold expired: record the refund as owed and the email as due.
   - Declined: the buyer can try again with a new key while the hold is active.

### Rules

- **No answer means unknown, not failed.** The worker asks the gateway about the payment by its key. If the gateway does not know the key, the charge is sent again with the same key while the hold is active, and otherwise the payment is closed.
- **A success is never ignored,** even for a payment already closed. A delayed charge request can still reach the gateway, and that buyer is owed a refund.
- **Each result is processed once.** Webhooks and worker checks use the same code, which acts only if the payment has not already been resolved the same way.
- **A payment can have only one refund,** with its own unique key.
- **Webhooks must be signed.** Otherwise anyone could tell Seatly that a payment succeeded. Seatly replies "received" only after saving the result.
- **Several workers can run at once.** A worker reserves an item for a limited time. If it crashes, the reservation runs out and another worker takes over.
- **Retries are limited, but a debt is never dropped.** See the limits below.

### Retry limits

Permanent failures, such as a declined card or an invalid email address, are not retried. Temporary failures are retried after 5 seconds, then with doubling delays up to 15 minutes. One failing item does not hold up the others.

| Work | Automatic retries stop | Then |
|---|---|---|
| Charge | When the hold expires | Only the outcome of the earlier attempt is checked |
| Check of an unknown payment | After 24 hours | Marked "needs attention", with an alert |
| Refund | After 24 hours, with a first alert after 1 hour | Marked "needs attention"; still recorded as owed |
| Email | After 24 hours | Marked as failed; the booking stays valid |

These times are starting values to adjust after testing.

Cancelling a booking works the same way: one transaction cancels it, frees the seats, and records the refund and email.

This is a small saga: separate steps, with a refund to undo a charge that cannot be used. The Seatly app coordinates it, and no saga framework is needed.

## Consequences

**Good**

- A crash at any point leaves a record of what still has to be done.
- Slow or unavailable gateway and email services delay work but do not lose it.

**Bad**

- If the gateway is slow, buyers who paid in time can be charged, refunded and left without seats. If tests show this is common, option C is the next step.
- Safety depends on the gateway: it must accept unique keys, return the original result for a repeated key, and answer questions about a key. The mock must do this, and so must any real gateway.
- An email can be sent twice after a crash.
- v1 has no administration page, so a person has to resolve "needs attention" items by hand.
- A buyer whose confirmation email fails for good never receives the link needed to cancel.
- Work starts after a short delay, because the worker checks for it at intervals.
- The outbox adds load to the one database and needs old entries removed.
- The buyer has to wait for, or check back on, the final result.

## How we will check it

Tests stop the app between every pair of steps, and make the gateway time out after charging, repeat results and deliver them late. After everything has settled, each charge has a confirmed booking or one full refund, never both unless the buyer cancelled, and every unresolved payment or refund is marked "needs attention".
