# Seatly

A high-concurrency ticket booking system, built to learn system design. Users browse events, hold seats for a limited time, pay, and get a confirmed booking.

- **Main rule:** a seat is never sold twice.
- **Stack:** ASP.NET Core, Blazor static server rendering, PostgreSQL 18, Azure (short test runs only).
- **Status:** phase 3b (edit events) built. Organizers can publish and edit events, and seats can be held through an HTTP endpoint, but there is no seat map and nothing can take a payment yet.

## Design

Read the relevant document before changing behaviour:

- [Requirements](docs/requirements.md): what v1 does and what is out of scope.
- [Decisions](docs/adr/README.md): accepted ADRs are binding, and the notes there list details that a later ADR changed. To change one, propose a new ADR that supersedes it; never rewrite an accepted ADR.
- [Diagrams](docs/architecture/): update them when a decision changes them.
- [Design review](docs/design-review.md): some issues are still open and name the stage where they must be handled.
- [User interface](docs/ui/README.md): the approved screens and their styles.
- [Build plan](docs/build-plan.md): the phases, in order. Build only the phase that is approved.

## Code

- Run and test commands are in the [README](README.md#run-it-locally).
- `src/Seatly.Web` holds the pages, endpoints and startup. Each module is its own project, and its public types live in the root namespace. Everything else is `internal`.
- `ModuleRuleTests` enforces [ADR 6](docs/adr/0006-modular-monolith.md). If it fails, fix the code, not the list of allowed dependencies.
- `SeatSql.IsFree` is the only definition of a free seat. Use it in every query about free seats.
- Follow [ADR 10](docs/adr/0010-access-data-with-ef-core.md) for transactions and seat updates.
- Organizer pages need `[Authorize(Policy = EventsModule.CanManageEvents)]`. Load an event for its organizer through `PublishedEvents.FindOwnedAsync`, which checks who may manage it ([ADR 11](docs/adr/0011-sign-in-with-identity.md)).
- Change a published event only through `EventEditor`. Only the name and start time may change, and a trigger refuses the rest ([ADR 13](docs/adr/0013-edit-published-events.md)).
- A POST endpoint that reads no form must check `IAntiforgeryValidationFeature` itself, as `SignOutEndpoint` does.
- Show times and prices only through `CountryView`, and read typed times with the event's country ([ADR 12](docs/adr/0012-show-times-and-prices-by-country.md)).
- Pages use static server rendering only. Do not add an interactive render mode.
- Add a migration with `dotnet tool restore`, then `dotnet ef migrations add <Name> -p src/Seatly.<Module> -s src/Seatly.Web -c <Module>DbContext -o Data/Migrations`.
- Package versions belong in `Directory.Packages.props`. Never set the app version in a file, because it comes from the Git tag.

## Rules

- Work in small phases. Stop for my review after each one.
- Follow GitHub Flow. `main` is the only permanent branch, and every change reaches it through a pull request.
- Name branches after the commit type, such as `feat/hold-seats`, `fix/expired-hold` or `docs/branching`. Each build phase is one branch.
- Merge with a merge commit. A `release:` label on the pull request tags and releases it after the merge, as described in the [build plan](docs/build-plan.md#versions-and-tags). Add that label, or tag by hand, only after my approval.
- Use conventional commits (`feat:`, `fix:`, `docs:`, `chore:`, ...).
- Never create Azure resources without my approval and a cost estimate.
