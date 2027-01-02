# 13. Edit a published event in both copies at once

**Status:** Accepted

**Date:** 2027-01-02

## Context

An organizer who finds a mistake after publishing cannot correct it, because F4 says that a published event never changes. [ADR 8](0008-share-event-data-with-seating.md) relies on that: Events and Seating each store the event's details, and the copies never need to be updated. A trigger on each table refuses every change.

Phase 3b allows two corrections: the name until the event starts, and the start time until the sale opens. Price, seats, country and on-sale time still never change.

## Options considered

**A. Update both copies in one transaction.** Publishing already works this way. The copies cannot disagree, and no dependency is added. An edit fails if either update fails.

**B. Update Events, and send the change to Seating afterwards.** The modules are less tied together. Until the change arrives, Seating accepts or refuses holds by the old start time. It also needs the outbox, which does not exist yet.

**C. Keep the details only in Seating.** Nothing has to be kept equal. It undoes ADR 8, and the event list would depend on the module that handles the sale.

## Decision

Use **A, one transaction**, because Seating decides about holds from its own copy, and that copy must be right as soon as the edit is saved.

**Saving an edit**

- Events locks its row, checks the edit, updates the row, and passes the transaction to Seating, which updates its copy. Only Seating's own code changes Seating's table.
- If Seating does not update exactly one row, nothing is saved.
- The ownership check from [ADR 11](0011-sign-in-with-identity.md) decides who may edit.

**Time limits**

- The limits are checked after the row is locked, against the database's clock at that moment. `now()` is not enough, because it returns the time when the transaction started, before any waiting.
- A new start time must be in the future and after the on-sale time.
- An edit that changes the start time after the sale has opened is refused as a whole. An edit that changes only the name is still saved.

**Fixed details**

- The triggers stay, but let the name and start time change. They still refuse a delete or any other change, even if the code has a mistake. They do not check the time limits.

**Two people editing at once**

- The form remembers the name and start time that it was opened with. If the stored values are different when it is saved, the edit is refused and the page shows the current values.

## Consequences

**Good**

- Holds use the new start time as soon as the edit is saved.
- Buyers are not blocked. Changing these columns does not conflict with the lock that a new hold takes on the event's row.
- No new column, table or dependency is needed.

**Bad**

- An event whose sale opens as soon as it is published can never have its start time corrected.
- An event can be renamed while it is on sale, so a buyer may see another name than the one they chose. Later pages show the current name, and emails already sent keep the old one.
- Code that reads the name or start time can no longer assume that it stays the same. Once a hold exists, only the name can still change, except in the case below.
- An edit checked just before the sale opens can be saved a moment after it. A hold made in between was checked against the old start time. This cannot sell a seat twice.

## How we will check it

- After an edit, both copies have the same name and start time. If Seating's update fails, neither has changed.
- The start time can change just before the sale opens and not after. The name can change just before the event starts and not after.
- An edit that waits for a lock until the sale has opened cannot change the start time.
- The database refuses a delete, and a change to any other column, in both tables.
- The second of two edits opened at the same time is refused.
- A hold succeeds while an unfinished edit has the event's row locked.
- Another organizer cannot edit the event, and an admin can.
