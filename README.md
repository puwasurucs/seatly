# Seatly

A high-concurrency ticket booking system, built to learn system design.

Users browse events, hold seats for a limited time, pay, and get a confirmed booking. The main rule: **a seat is never sold twice**.

**Status:** Organizers can publish events and correct their name and start time, and buyers in Sri Lanka and Sweden see them with their own times and prices. Seats can be held only through an HTTP endpoint, because there is no seat map yet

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

The app listens on http://localhost:5064. To publish events, create an account first. The command asks for a password of at least 12 characters, and running it again replaces the password and the role:

```shell
dotnet run --project src/Seatly.Web -- set-user you@example.com --role organizer
```

The other role is `admin`. The sign-in cookie needs HTTPS. Chrome and Firefox make an exception for localhost. In a browser that does not, start the app with `--launch-profile https`. `/health` checks the database, and `/version` names the exact build.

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
