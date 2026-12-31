# 8. Copy an event's sale details to Seating

**Status:** Accepted

**Date:** 2026-12-31

## Context

Events owns an event's name, price, on-sale time and start time. ADR 6 lets a module read only its own tables, and lets only Events depend on Seating. As a result, nobody can enforce these rules:

- Seating receives hold requests, but cannot see when sales open or end (F3).
- Bookings starts charges, but cannot see the price (F2).
- Bookings handles cancellation, but cannot see when the 24-hour limit starts (F13).

Letting Seating call Events would create a cycle, which the automated boundary test rejects.

## Options considered

**A. Copy the details to Seating.** Events passes them on when it publishes the event. No new dependency, and a hold needs data from one module only. The same facts are stored twice.

**B. Send holds through Bookings, which may read Events.** Each fact is stored once. Every hold attempt, including the 90% that fail, then passes through three modules, and Bookings gets a new dependency.

**C. Merge Events and Seating.** No boundary to cross. The module that protects the main rule also gets organizer accounts and publishing.

## Decision

Use **A, copy the details**, because an event cannot change after it is published (F4), so the copy can never become outdated.

- Publishing saves the event, its seats and the copied details in one transaction.
- Seating checks the on-sale time and start time for every hold attempt, using the database's clock.
- Bookings gets the price, start time and event name from Seating, which it may already use.

## Consequences

**Good**

- The dependency rules in ADR 6 stay as they are.
- A hold attempt does not need the Events module.

**Bad**

- If editing events is added later, both copies must change together. That needs a new decision.
- Seating stores a price that it does not use itself.

## How we will check it

- Holds are refused just before the on-sale time and just after the event starts, and accepted in between.
- The amount charged matches the published price.
- The automated boundary test still passes.
