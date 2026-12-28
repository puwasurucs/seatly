# Seatly

A high-concurrency ticket booking system, built to learn system design.

Users browse events, hold seats for a limited time, pay, and get a confirmed booking. The main rule: **a seat is never sold twice**.

**Status:** Design phase

## Planned v1 features

- Browse events and see seat availability
- Hold seats for a limited time, with automatic release when the hold expires
- Pay for held seats, with idempotent payments so a retry never charges twice
- Get a confirmed booking once payment succeeds

## Stack

.NET and Azure. The architecture is not decided yet.

## License

[MIT](LICENSE)
