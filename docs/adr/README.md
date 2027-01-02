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
| [0008](0008-share-event-data-with-seating.md) | Copy an event's sale details to Seating | Accepted |
| [0009](0009-refine-checkout-and-hold-limits.md) | Refine the checkout and hold limits | Accepted |
| [0010](0010-access-data-with-ef-core.md) | Access data with EF Core and one shared connection | Accepted |
| [0011](0011-sign-in-with-identity.md) | Sign in with ASP.NET Core Identity and shared keys | Accepted |
| [0012](0012-show-times-and-prices-by-country.md) | Show times and prices for the visitor's country | Accepted |
| [0013](0013-edit-published-events.md) | Edit a published event in both copies at once | Accepted |

## Notes

Later ADRs change some details of earlier ones. Where they differ, the later one applies:

| Earlier text | Now |
|---|---|
| ADR 4: a buyer whose email fails never gets the booking link | The confirmation page shows it too (F12) |
| ADR 5: webhooks share the checkout limit | They have their own limit (ADR 7) |
| ADR 5: buyers who hold seats can still pay during overload | Limits protect connections, but all queries share the database's processors, so checkout can still slow down (design review, issue 3) |
| ADR 7: waiting for the gateway uses the checkout limit | It has its own limit, which does not count towards the database connections (ADR 9) |
| ADR 7: IPv6 is counted by /64 | It is counted by /56 (ADR 9) |
| ADR 7: the network address is stored only while the hold is active or being paid for | It is deleted by a regular cleanup soon after (ADR 9) |
| ADR 8: a published event never changes, so the copy cannot become outdated | The name and start time can change, in both copies at once (ADR 13) |

Also:

- ADR 7 adds to ADRs 1, 4 and 5, ADR 8 adds to ADR 6, and ADR 12 adds the country to the copy in ADR 8. Read them together.
- ADR 8 says that ADR 6 lets only Events depend on Seating. Bookings may depend on Seating too. The point is that Seating may not depend on Events.
- ADR 1 quotes estimates for a 100-seat event with 10,000 people waiting. The decision still holds for the current estimates in the [requirements](../requirements.md): the database still settles every conflict, and there is less competition per seat.
