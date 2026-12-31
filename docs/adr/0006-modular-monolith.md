# 6. Build a modular monolith

**Status:** Accepted

**Date:** 2026-12-31

## Context

Seatly has four business areas, Events, Seating, Bookings and Payments, plus background work. One developer builds it, who already has experience with microservices and wants to learn how to build a modular monolith well. [ADR 4](0004-payment-flow-and-recovery.md) relies on one transaction that covers seats, bookings, payments and pending work. The expected bottleneck is the database, which every style would have to deal with.

## Options considered

**A. Modular monolith.** One app with strict internal modules. Simplest to build, run and debug, and keeps the single transaction. Everything is deployed and scaled together, and boundaries hold only if they are enforced.

**B. App plus worker.** The same code, with background work deployed separately. Web traffic cannot starve refunds and emails. Two deployments to run and keep compatible with one database.

**C. Microservices.** Independent scaling and failure, and the most practice with distributed systems. No transaction can cover seats, bookings and payments, so confirming a booking becomes a chain of messages with an undo for each step. Needs a message broker, more monitoring and more money.

## Decision

Use **A, a modular monolith**, because building one well is a learning goal of this project, it is the simplest to finish, and it leaves a way to split parts out later.

- The modules are Events, Seating, Bookings and Payments. The background worker runs inside every copy of the app.
- A module uses another only through its public interface, and reads and changes only its own tables. Each module has its own database schema.
- The outbox is the one shared exception: any module may add work to it, and only the worker processes it.
- Code dependencies go one way: Bookings depends on Seating and Payments, and Events depends on Seating. Payments reports results through an interface that it defines and Bookings implements, so it does not depend on Bookings.
- Modules may take part in one shared transaction. This is deliberate: it is what makes confirming a booking safe and simple.
- An automated test fails the build when a module breaks these rules.
- The worker has its own small share of database connections, separate from the load limits in [ADR 5](0005-handle-on-sale-spikes.md).

### When to split something out

Growing complexity alone is not a reason, because separate services add complexity of their own. Split a part out when there is evidence that:

- background work falls behind during sales: move the worker to its own deployment, option B, which keeps the shared transaction
- one module needs to scale, fail or be released independently of the others
- a separate team takes over a module

## Consequences

**Good**

- One thing to deploy, and a request can be followed in one place.
- Confirming or cancelling a booking stays a single transaction.
- Clear modules show where a later split could happen.

**Bad**

- A serious fault in one module, such as running out of memory, takes down all of them in that copy.
- Everything is scaled together, even if only seat maps are busy.
- Splitting later is not free. Seating, Bookings and Payments share a transaction, so separating any of them means replacing it with messages and undo steps. Events and the worker are easier to move.
- Boundaries need discipline, and the automated test covers code but not every possible query.
- The project gives less practice with communication between services. This matters less here, because the owner already has that experience.

## How we will check it

- The automated boundary test runs on every change.
- The overload test from ADR 5 also confirms that refunds and emails keep being processed.
