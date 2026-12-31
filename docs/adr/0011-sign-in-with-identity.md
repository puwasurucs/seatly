# 11. Sign in with ASP.NET Core Identity and shared keys

**Status:** Accepted

**Date:** 2026-12-31

## Context

Organizers sign in to publish events (F1), and an admin manages everyone's events. Buyers have no account. Seatly runs as at least two copies, and any of them can receive any request, so a sign-in on one copy must work on the others. A new password or a removed role should apply at once.

## Options considered

**A. ASP.NET Core Identity, with roles.** Provides password hashing, lockout, roles and session checks, and room for two-factor sign-in. It adds seven tables, most of them unused for now.

**B. Our own users table and the cookie handler.** One table and less to learn. Lockout, ending sessions and safe password checks become our own security code.

**C. An external identity provider.** No passwords in Seatly. It needs an account with another company, and local runs and tests would depend on it.

## Decision

Use **A, ASP.NET Core Identity**, because security code is better reused than written. Learning Identity is also a goal of this project.

**Accounts**

- The project owner creates accounts with the `set-user` command. There is no public sign-up. The command also replaces a password or role, which ends the account's sessions.
- Identity stays inside Events. Other code sees a small class for signing in and out, never Identity's own types.
- Passwords have 12 to 128 characters, with no rules about kinds of characters. They are hashed with PBKDF2, SHA-512 and 220,000 rounds, as OWASP advises.
- Five wrong passwords lock an account for 15 minutes. The answer is the same for an unknown email, a wrong password and a locked account.

**Permissions**

- A page asks for a named policy, "can manage events". Only Events knows which roles meet it: organizer and admin.
- A role cannot answer "is this your event?". Events checks that itself when it loads an event, so that no page can forget it: the user is the event's organizer, or an admin.

**Sessions**

- A session lasts 8 hours and is not extended. Its cookie is sent only to `/organizer`.
- Every organizer request reads the account and its roles from the database. This is affordable because there are few organizers, and buyers never send the cookie.
- The keys that protect cookies and the check page are stored in PostgreSQL, in the `web` schema. The `migrate` command creates the first one, so that two new copies cannot each create their own.
- Forms are protected against other sites by the headers that browsers send, which .NET 11 checks by default. An endpoint that does not read a form must check the result itself.

## Consequences

**Good**

- Any copy can handle any request, and a restart signs nobody out.
- A new password, a removed role or a lifted lockout applies to the next request.
- Editing events can use the same ownership check.

**Bad**

- Anyone who can read the database can read the keys and forge a sign-in, because the keys are not encrypted there. Phase 10 decides whether Azure Key Vault should encrypt them.
- Many password guesses at the same moment can get past the limit of five, because Identity checks a password before it counts a failure. The limits per network address in phase 8 reduce this.
- Anyone who knows an account's email can keep it locked.
- There is no two-factor sign-in and no way to reset a forgotten password, except the command.

## How we will check it

- A sign-in and a check page from one copy work on another, with keys from the database.
- Tests cover the lockout, ended sessions, a removed role, another organizer's event, and forms from another site.
