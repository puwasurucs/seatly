# Architecture decision records

One decision per file. An accepted ADR is never rewritten; a new ADR supersedes it.

| ADR | Decision | Status |
|---|---|---|
| [0001](0001-prevent-double-booking.md) | Prevent double booking with conditional updates | Accepted |
| [0002](0002-expire-holds-by-time.md) | Expire holds by checking the time | Accepted |
| [0003](0003-use-postgresql.md) | Use PostgreSQL as the primary database | Accepted |
| [0004](0004-payment-flow-and-recovery.md) | Refund late payments and finish work through an outbox | Accepted |
| [0005](0005-handle-on-sale-spikes.md) | Start without a cache and limit the load during spikes | Accepted |
| [0006](0006-modular-monolith.md) | Build a modular monolith | Accepted |
| [0007](0007-protect-checkout-and-holds.md) | Protect checkout and holds against slow gateways and abuse | Accepted |

## Notes

- ADR 7 adds to ADRs 1, 4 and 5. Read it together with them.
- ADR 1 quotes estimates for a 100-seat event with 10,000 people waiting. The decision still holds for the current estimates in the [requirements](../requirements.md): the database still settles every conflict, and there is less competition per seat.
