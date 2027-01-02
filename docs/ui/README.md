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

## Organizer: edit events

**Status:** Approved 2027-01-02

![Your events, edit before the sale, edit during the sale, and a change by someone else](edit.png)

- The header links to "Your events" on every organizer page. The image does not show this.
- "Your events" is the first page after signing in. Events that have not started come first, soonest at the top. An admin sees every event, with the organizer's email.
- The form shows only what can still change. The other details are listed below it.
- Saving returns to the list, which confirms the change. There is no check page, because a mistake can be corrected.
- If someone else changed the event, the form shows the current details and nothing is saved.
- The warning on "Check and publish" becomes: "After publishing, you can change only the name and the start time, and the start time only until the sale opens. You cannot cancel the event."

## Messages

![Messages shown when something goes wrong](messages.png)

Blue is information, yellow means that the buyer can choose or try again, and red is a payment problem or an outage. Every message says what happened to the buyer's seats or money.

## Choices made here

- A visitor chooses Sri Lanka or Sweden at the top of the page, and sees times and prices for that country ([ADR 12](../adr/0012-show-times-and-prices-by-country.md)). The images were made before this and show only kronor.
- Organizer pages have no such choice, because leaving the form would lose what was typed. The form has a "Country" field, and the check page shows both countries.
- Times always name their time zone, and dates always show the year.
- Organizer pages also have a "Sign out" button, a message next to each wrong field, and an "Access denied" page. The images do not show them.
