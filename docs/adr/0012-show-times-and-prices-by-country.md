# 12. Show times and prices for the visitor's country

**Status:** Accepted

**Date:** 2026-12-31

## Context

Seatly is mainly used in Sri Lanka, and is also offered in Sweden. An organizer in one country can sell to buyers in the other. The two countries differ in time zone and currency, and only Sweden changes its clocks. The pages are rendered on the server, which does not know where a visitor is.

## Options considered

**A. The visitor chooses a country.** One click, kept in a cookie. The server converts everything, so no script is needed. A visitor who does not choose sees the default country.

**B. A script reads the browser's time zone.** Nothing to choose. It says nothing about currency, gives a traveller a time zone they may not expect, and shows nothing until the script has run.

**C. Guess the country from the network address.** Nothing to choose. It needs a lookup service, and is wrong for VPNs and many mobile networks.

## Decision

Use **A, the visitor chooses**, because one choice settles both time and currency.

- An event has a country of its own: where it takes place. The organizer picks it in the form. It decides how the typed times and the price are read, whatever country the organizer chose for viewing.
- The event keeps its country, its original price and its times in UTC. Nothing converted is saved.
- Seating's copy of the event ([ADR 8](0008-share-event-data-with-seating.md)) has the country too, because a price means nothing without its currency.
- Visitors see Sri Lanka until they choose. The event page also shows the venue's own time when it differs, for buyers who travel there.
- One krona is always 30 rupees. Converted prices are rounded to two decimals.
- A time that a clock change skips or repeats is refused, because nobody can know which moment was meant.

## Consequences

**Good**

- Holds and sale times are unaffected. They compare exact moments with the database's clock.
- Everyone in the same country sees the same price for as long as the event is on sale.

**Bad**

- The rate is not the real one, so a buyer abroad pays more or less than the market rate.
- The same page now differs per visitor. A page cache, if ADR 5 ever needs one, must keep one copy per country.
- A country with several time zones, such as Australia, needs a time zone per event.
- If a government changes its clock rules after an event is published, the saved moment stays the same and the local time shifts.

## Left for later

- Phase 5 decides which currency a buyer is charged in. A payment must store its exact amount and currency, so that a refund matches it.
- Cancellation closes exactly 24 hours before the start. Around a clock change that is a different local time, so phase 7 must show the exact closing time.

## How we will check it

- A Swedish event in winter and in summer shows the right time and price in both countries.
- The event's country decides what the organizer typed, even when another country is chosen for viewing.
- Skipped and repeated times are refused in Sweden, and accepted in Sri Lanka.
