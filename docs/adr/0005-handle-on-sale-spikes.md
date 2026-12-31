# 5. Start without a cache and limit the load during spikes

**Status:** Accepted

**Date:** 2026-12-31

## Context

At the largest on-sale, 50,000 people arrive within about 30 seconds. That is about 8,333 seat map loads and 3,333 hold attempts per second, against one PostgreSQL server. If requests pile up, everything slows down, including payments from buyers who already hold seats.

## Options considered

### Serving the seat map

**A. Read the database.** Always current and nothing extra to build. Every load runs a query that competes with hold attempts.

**B. Cache in each app copy, refreshed about once a second.** With 4 copies, about 4 queries per second per event instead of 8,333. The map can be a second old and differ between copies.

**C. Shared cache or content network.** One consistent map, and a content network also takes traffic away from the app. Another component to run, pay for and recover.

### Letting buyers in

**D. No protection.** Nothing to build. Under overload everyone gets timeouts and refreshes, which adds load.

**E. Limit the load.** Each app copy handles a fixed number of requests at once and quickly answers "busy" to the rest. Unfair, because the fastest retry wins.

**F. Waiting room.** Fair and predictable. Needs places in line, admission passes and handling of people who leave. 50,000 people checking their place every 5 seconds is 10,000 requests per second.

## Decision

Use **A, read the database**, and **E, limit the load**. Both are the simplest option that is safe to start with. A cache or waiting room is added only when a load test shows the need.

### Seat map

- The layout is fixed after publishing, so the browser loads it once. After that, Seatly sends only whether each seat is free, as 1 bit per seat, about 1.25 KB for 10,000 seats.
- The page shows one block of rows at a time. A small script fills in which seats are free. The page keeps no live connection open.
- The query lives in one place in the Seating component, so that adding option B is a small change.

### Load limits

- Each app copy has separate limits for seat maps, for hold attempts, and for checkout. Checkout covers payments, gateway webhooks and cancellations.
- The limits together stay below the copy's number of database connections, so browsing cannot take the connections that checkout needs.
- A request over the limit is not queued. It gets "busy, please try again" with a random delay of a few seconds, so that retries spread out.
- The limits are settings, chosen from load test results.

### When to change this decision

| If a load test at full peak shows | Then |
|---|---|
| Fewer than 95% of seat map loads finish within 1 second, or map queries push hold attempts past that target | Add option B, the in-app cache |
| Still too slow with the cache | Consider option C |
| Too many buyers are told "busy", or fairness becomes a requirement | Consider option F |

A "busy" answer counts as a miss against the 95% target. Otherwise, rejecting everyone quickly would pass the test.

## Consequences

**Good**

- No new component, and the first load test measures a real baseline.
- Overload makes some requests fail quickly instead of all requests slowly.
- Buyers who hold seats can still pay while others are turned away.

**Bad**

- The first version is expected to miss the seat map target. One load can read 10,000 seats, so 8,333 loads per second is up to 83 million rows per second.
- Seatly may not claim to meet its latency target until a load test at full peak passes.
- Access is unfair and favours bots and fast refreshers.
- Limits that are too low turn buyers away needlessly, and limits that are too high do not protect the database.
- The limits apply per copy, so they must be reviewed whenever the number of copies changes.

## How we will check it

A load test raises traffic in steps up to the full peak and records response times, "busy" answers and database load at each step. During the overload steps, checkout still meets its target.
