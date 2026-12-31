# Seatly

A high-concurrency ticket booking system, built to learn system design. Users browse events, hold seats for a limited time, pay, and get a confirmed booking.

- **Main rule:** a seat is never sold twice.
- **Stack:** ASP.NET Core, Blazor static server rendering, PostgreSQL 18, Azure (short test runs only).
- **Status:** design complete, nothing built yet.

## Design

Read the relevant document before changing behaviour:

- [Requirements](docs/requirements.md): what v1 does and what is out of scope.
- [Decisions](docs/adr/README.md): accepted ADRs are binding, and the notes there list details that a later ADR changed. To change one, propose a new ADR that supersedes it; never rewrite an accepted ADR.
- [Diagrams](docs/architecture/): update them when a decision changes them.
- [Design review](docs/design-review.md): some issues are still open and name the stage where they must be handled.
- [User interface](docs/ui/README.md): the approved screens and their styles.
- [Build plan](docs/build-plan.md): the phases, in order. Build only the phase that is approved.

## Rules

- Work in small phases. Stop for my review after each one.
- Use feature branches. Never commit directly to `main`.
- Use conventional commits (`feat:`, `fix:`, `docs:`, `chore:`, ...).
- Never create Azure resources without my approval and a cost estimate.
