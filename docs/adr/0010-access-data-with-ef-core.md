# 10. Access data with EF Core and one shared connection

**Status:** Accepted

**Date:** 2026-12-31

## Context

[ADR 1](0001-prevent-double-booking.md) sends up to 4 conditional updates to the database together, and needs to know which of them succeeded. [ADR 6](0006-modular-monolith.md) gives each module its own schema and lets several modules take part in one transaction. The schemas also need versioned changes.

## Options considered

**A. EF Core, with `NpgsqlBatch` for seat updates.** EF Core does ordinary reads, writes and migrations. Seat updates are handwritten SQL, sent as one batch with a result per seat. Two ways to access data must be understood.

**B. EF Core only.** One way to access data. `ExecuteUpdate` makes one round trip per seat. `SaveChanges` can send updates together, but must read the seats first.

**C. Dapper and Npgsql.** All SQL is visible. Dapper does not batch, so seat updates need `NpgsqlBatch` anyway, and migrations need another tool.

## Decision

Use **A, EF Core with `NpgsqlBatch` for seat updates**, because the most important SQL stays explicit and everything else stays simple.

- Each module has its own internal `DbContext`, schema, migrations and migration history.
- All modules in a request share one database connection. The module that starts a transaction passes it to the others as an argument, and they join it.
- There are no foreign keys between schemas.
- EF Core's automatic retries stay off. They conflict with transactions that we start ourselves, and could repeat work when the answer to a commit is lost.
- Migrations run through an explicit `migrate` command, never when the app starts. Several copies start at once, and the running app should not need the right to change tables.
- Names in the database use snake_case, so that handwritten SQL needs no quotes.

## Consequences

**Good**

- A transaction across modules is visible in the code, because it is passed as an argument.
- The seat updates can be read and tested as the SQL that really runs.

**Bad**

- Modules cannot run queries at the same time within one request, because they share a connection.
- A module that does not join the open transaction can fail when it saves, because EF Core then tries to start a second one on the same connection.
- The database does not check references between modules, such as a booking that names a missing hold.
- The `migrate` command must be run before a new version starts.
- The module tests see EF Core mappings, but not handwritten SQL that uses another module's schema. Review has to catch that.

## How we will check it

- A test commits and rolls back one transaction across two modules.
- A test fails when a model changes without a migration.
- The concurrency test in phase 2 checks the seat updates.
