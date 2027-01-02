# Build plan

**Status:** Approved 2026-12-31

v1 in ten phases, and a small phase 3b that was added later. Each phase is one branch and one pull request, and ends with a review by the project owner. A phase starts only after the previous one is approved.

The order puts the main rule first: a seat is never sold twice. Everything runs locally until phase 10.

| # | Phase | Release | Done when |
|---|---|---|---|
| 1 | Foundation | `v0.1.0` | An empty app runs against PostgreSQL, and the module rules are tested |
| 2 | Hold seats | `v0.2.0` | Many buyers compete for the same seats, and no seat has two owners |
| 3 | Create events | `v0.3.0` | An organizer can publish an event, and buyers can see it |
| 3b | Edit events | `v0.3.1` | An organizer can correct their own event, and an admin any event |
| 4 | Seat map | `v0.4.0` | A buyer can choose and hold seats in the browser |
| 5 | Pay and confirm | `v0.5.0` | A buyer can pay and see a confirmed booking |
| 6 | Recover from failures | `v0.6.0` | Stopping the app at any step loses no payment, refund or email |
| 7 | Cancel a booking | `v0.7.0` | A buyer can cancel through the booking link and is refunded |
| 8 | Protect against overload | `v0.8.0` | A slow gateway or a greedy script does not stop other buyers |
| 9 | Local load test | `v0.9.0` | The load test works, and shows where the app slows down first |
| 10 | Azure load test | `v1.0.0` | Measured results at full peak, and everything deleted afterwards |

## Versions and tags

Versions follow [Semantic Versioning 2.0.0](https://semver.org/). A version below 1.0.0 means that Seatly is not finished and anything may still change.

| Change | Version | Example |
|---|---|---|
| A phase is finished | Next minor version | `v0.2.0` to `v0.3.0` |
| A bug is fixed between phases | Next patch version, or part of the next release | `v0.2.0` to `v0.2.1` |
| Only documents change | No new version | |

Phase 3b is an exception. It adds a feature but gets a patch version, because it completes phase 3.

- The project owner decides whether a pull request makes a release by adding one label: `release:minor`, `release:patch` or `release:major`. A pull request without a label makes no release.
- After a labelled pull request is merged and the build passes on `main`, its merge commit gets an annotated Git tag, such as `v0.2.0`, and a GitHub release with generated notes.
- A label added after the merge works too: run the `release` job again, before anything else is merged.
- A published tag is never moved or reused. A mistake gets a new patch version.
- The tag is the only place where the version is set. The build reads it, and the app reports it, so test results can name the exact version.
- Release candidates and `v1.0.0` are tagged by hand, because both tags are on the same commit. Phase 10 tests a release candidate, `v1.0.0-rc.1`. If it meets the targets, the same commit is tagged `v1.0.0`. If not, the fix becomes `v1.0.0-rc.2` and is tested again.
- After `v1.0.0`, a new feature raises the minor version, a fix raises the patch version, and a breaking change raises the major version.

## 1. Foundation

- The app with its four modules, one database schema per module, and PostgreSQL 18 in Docker.
- Tests that start their own PostgreSQL container.
- The automated test for the module rules ([ADR 6](adr/0006-modular-monolith.md)).
- A build that runs all tests on every pull request.
- The version taken from the Git tag and reported by the app.

## 2. Hold seats

- Seats, holds, conditional updates and expiry by time ([ADRs 1](adr/0001-prevent-double-booking.md) [and 2](adr/0002-expire-holds-by-time.md)).
- The HTTP endpoint for holding seats, with the secret cookie ([ADR 7](adr/0007-protect-checkout-and-holds.md)).
- Refusing holds before the sale opens and after the event starts ([ADR 8](adr/0008-share-event-data-with-seating.md)).
- Tests create events directly, because there is no organizer page yet.

**Main test:** many overlapping holds of 1 to 4 seats at the same time, through two copies of the app. No seat has two owners, and no hold has only some of its seats.

Covers F3, F6, F7, F8 and F18 (making a hold).

## 3. Create events

- Organizer sign-in, create, check and publish. The public event list.
- Publishing saves the event, its seats and the copied details in one transaction.
- Sign-in with ASP.NET Core Identity, with roles, a named policy and an ownership check ([ADR 11](adr/0011-sign-in-with-identity.md)). The project owner creates accounts with a command.
- Times and prices for Sri Lanka and Sweden ([ADR 12](adr/0012-show-times-and-prices-by-country.md)).

Covers F1, F2, F4 and F20, and the event list in F5.

## 3b. Edit events

- A list of an organizer's events, and a page to edit one.
- The name can change until the event starts, and the start time until the sale opens. Nothing else can change.
- The ownership check from ADR 11 decides who may edit.

How both copies of the event change together is in [ADR 13](adr/0013-edit-published-events.md), and the screens are in the [user interface](ui/README.md#organizer-edit-events).

Covers the changes in F4.

## 4. Seat map

- The seat map page and its script, and availability at 1 bit per seat ([ADR 5](adr/0005-handle-on-sale-spikes.md)).
- The messages for seats just taken, not on sale yet and sale ended.

Covers the rest of F5.

## 5. Pay and confirm

- The mock gateway as a separate app, with signed webhooks.
- Details, summary, payment and confirmation pages, with the booking link.
- Results are applied once, in the locking order from [ADR 7](adr/0007-protect-checkout-and-holds.md) and [ADR 9](adr/0009-refine-checkout-and-hold-limits.md).
- Every page and endpoint for a hold is below `/holds/{id}`, because the secret cookie is sent only there.
- The single retry after a deadlock (ADR 7). Holds alone cannot deadlock on seats, so phase 2 left it out.
- A payment that does not confirm a booking is recorded as owed a refund. Phase 6 pays it back.

Covers F9, F16 and F18 (paying), and F10 and F12 except the email.

**Decide first:** which currency a buyer is charged in, when it differs from the event's (ADR 12).

## 6. Recover from failures

- The outbox and the background worker: unknown payments, refunds and emails, with retry limits ([ADR 4](adr/0004-payment-flow-and-recovery.md)).
- Payment checks and refunds do not wait behind emails (design review, issue 13).
- The mock can decline, answer slowly, time out after charging, and repeat or delay results.
- A fake email provider that keeps messages instead of sending them.

**Main test:** stop the app between every pair of steps. Afterwards, each charge has a confirmed booking or one full refund.

Covers F17 and the emails in F10 and F12.

## 7. Cancel a booking

- The manage-booking page, the 24-hour limit and the refund.
- Tests that hold, confirm and cancel the same seats at the same time.

Covers F11, F13, F14 and F15.

## 8. Protect against overload

- Separate load limits, including gateway waits ([ADRs 5](adr/0005-handle-on-sale-spikes.md) [and 9](adr/0009-refine-checkout-and-hold-limits.md)).
- The limit on active holds and hold attempts per network address, and the cleanup of stored addresses.
- The remaining messages.

**Decide first:** which load limit the payment page's repeated checks count towards. No ADR covers them. The suggestion is their own small limit, so that waiting buyers cannot block new payments.

Covers F19.

## 9. Local load test

- A load test that raises traffic in steps and checks afterwards that no seat was sold twice.
- Starting values for the load limits.
- Whether rejected holds cost too much. Each one writes and undoes a hold row, and its foreign key briefly locks the event's row. The next step is the unlocked check in [ADR 1](adr/0001-prevent-double-booking.md).

A laptop shows whether the behaviour is correct, not whether it is fast enough ([ADR 3](adr/0003-use-postgresql.md)).

## 10. Azure load test

**Before anything is created:** a cost estimate and the project owner's approval, a budget alert, and one command that deletes everything (design review, issue 7). Only the fake email provider is used.

- Enough app copies are started before the test (issue 10).
- The full peak is measured against the targets in the [requirements](requirements.md). This answers issue 3.
- If the seat map misses its target, the in-app cache is the next step, in a new ADR.
- Everything is deleted, and the deletion is confirmed.
