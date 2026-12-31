# 3. Use PostgreSQL as the primary database

**Status:** Accepted

**Date:** 2026-12-31

## Context

[ADR 1](0001-prevent-double-booking.md) needs a database that can claim up to 4 seats in one all-or-none transaction. The largest sale sends about 3,333 hold attempts per second to one event. Development and testing are local and need the database to run in Docker. Azure is created for short test runs and then deleted.

## Options considered

Prices are US dollar list prices per hour for Sweden Central on 2026-12-31, without storage. The region and the size (8 vCores, or 10,000 request units per second) are **ASSUMPTIONS**.

**A. Azure SQL Database, $1.34.** Relational, with transactions across any rows, and familiar. SQL Server also runs in Docker, but it is not the same product as Azure SQL Database, and one important default differs: whether reads wait for writes.

**B. PostgreSQL, $0.75.** Relational and equally able to do the job. The same engine and major version run in Docker and in Azure Database for PostgreSQL Flexible Server. Each connection is a server process, so many connections are expensive. There is more to learn.

**C. Cosmos DB, $0.80.** Scales out across many events. A transaction works only within one partition, and a partition is limited to 10,000 request units per second. All seats of an event would share that limit, leaving about 3 units per hold attempt, less than a small write is expected to cost (**ASSUMPTION:** about 5).

## Decision

Use **B, PostgreSQL**, as the only store for Seatly's state, because the same engine runs locally and in Azure, it costs less per hour, and learning it is part of the project.

- Use PostgreSQL 18, from the official `postgres:18` image locally and Azure Database for PostgreSQL Flexible Server in Azure.
- Automated tests start their own temporary PostgreSQL container, so they run against the real engine.
- Seat changes use the default read committed isolation level. When two buyers want the same seat, the second update waits for the first, then checks its condition again on the updated row. A stale read therefore cannot cause a double booking.
- Each app copy keeps a small, limited connection pool. The PgBouncer connection pooler built into Flexible Server is turned on only if load tests show it is needed.
- The database size is chosen from load test results, not in advance.
- A standby server is turned on only for tests of availability.

## Consequences

**Good**

- One transaction can change seats, bookings, payments and pending work together.
- Local tests exercise the same locking behaviour as Azure.
- Reading the seat map does not block buyers who are claiming seats.
- It does not tie Seatly to one cloud provider.

**Bad**

- All writes go to one server. If it cannot handle the peak, the choices are a larger server, admitting fewer buyers at once, or splitting data by event, which does not help a single popular event.
- The database is a single point of failure. Seatly stops selling when it is down, as the requirements accept.
- Azure commits to 99.9% for a server without a standby, which leaves no allowance for failures in the app. Running for real at 99.9% would need the zone-redundant standby, committed at 99.99%, for about twice the compute price (**ASSUMPTION**).
- Too many connections can slow or exhaust the server, so pool sizes across all app copies must be managed together.
- Every update leaves an old row version behind to be cleaned up. Seats that change hands often create many, so this needs watching in load tests.
- It is less familiar, so some problems will take longer to diagnose.
- A laptop container shows whether the behaviour is correct, not whether it is fast enough. Performance results count only when measured in Azure.

## How we will check it

- Concurrency tests run against a PostgreSQL container on every change.
- A load test in Azure reaches 3,333 hold attempts per second on one event, with 95% completing within 1 second.

## Depends on later decisions

- How the seat map is served at 8,333 loads per second, and whether buyers are admitted gradually: ADR on on-sale spikes.
