# Seatly

A high-concurrency ticket booking system, built to learn system design.

Users browse events, hold seats for a limited time, pay, and get a confirmed booking. The main rule: **a seat is never sold twice**.

**Status:** Seats can be held through an HTTP endpoint. There are no pages for buyers or organizers yet

## Planned v1 features

- Browse events and see seat availability
- Hold seats for a limited time, with automatic release when the hold expires
- Pay for held seats, with idempotent payments so a retry never charges twice
- Get a confirmed booking once payment succeeds
- Cancel a booking through a secret link, with a full refund

Payments go to a mock gateway that can decline, respond slowly and repeat itself. No real money is involved.

## Stack

ASP.NET Core with Blazor, PostgreSQL and Azure, built as a modular monolith.

## Run it locally

You need the .NET 11 SDK and Docker.

```shell
docker compose up -d --wait
dotnet run --project src/Seatly.Web -- migrate
dotnet run --project src/Seatly.Web
```

The app listens on http://localhost:5064. `/health` checks the database, and `/version` names the exact build.

Run all tests with `dotnet test`. They start their own PostgreSQL container, so only Docker has to be running.

## Design

- [Requirements](docs/requirements.md)
- [Architecture diagrams](docs/architecture/)
- [Architecture decisions](docs/adr/README.md)
- [Design review](docs/design-review.md)
- [User interface](docs/ui/README.md)
- [Build plan](docs/build-plan.md)

## License

[MIT](LICENSE)
