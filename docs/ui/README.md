# User interface

**Status:** Approved 2026-12-31

The screens for v1. The images show sample data. The rules behind each screen are in the [requirements](../requirements.md).

## Principles

- Plain HTML forms, links and buttons on static Blazor pages, with light CSS and no component library.
- Scripts are used only for the seat map, the countdown and checking for a payment result.
- Every page works on a phone and with a keyboard. Colour is never the only sign of a state.

| Use | Value |
|---|---|
| Headings, body text | Familjen Grotesk, Inter |
| Text, page background | `#14171F`, `#F4F5F8` |
| Links and main buttons | `#1B3A8C` |
| Selected seats and the countdown | `#FFB81C` |
| Cancel button | `#A3201A` |

## Buyer: choose seats

![Event list, seat map, and seat map on a phone](choose.png)

- The map shows 10 rows at a time. Row A is at the front. Wide rows scroll sideways.
- A free seat has a blue outline and its number, a selected seat is filled, and a taken seat is grey with a cross.
- The map does not update by itself. The buyer uses "Refresh availability".
- A fifth seat cannot be selected.

## Buyer: pay

![Your details, check and pay, and payment in progress](pay.png)

- The countdown shows how long the seats are held. It is only a display: the database decides when a hold has ended.
- "Payment in progress" checks for the result every few seconds. "Check now" does the same by hand.

## Buyer: after booking

![Confirmation, manage booking, and booking cancelled](booking.png)

- Opening the booking link never cancels anything. Only the button does.

## Organizer

![Sign in, create event, check and publish, and event published](organizer.png)

## Messages

![Messages shown when something goes wrong](messages.png)

Blue is information, yellow means that the buyer can choose or try again, and red is a payment problem or an outage. Every message says what happened to the buyer's seats or money.

## Choices made here

- Prices are in Swedish kronor. There is one currency.
- v1 has no list of an organizer's own events, because no requirement asks for one.

## Not decided

- How an organizer gets an account. See phase 3 of the [build plan](../build-plan.md).
