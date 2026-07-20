# ADR 0013: Backend-owned identity and browser Google sign-in

- Status: Accepted for Community Phase A
- Date: 2026-07-20

## Context

The desktop is a public client and cannot protect a client secret or treat a
provider token as a durable KeyDeck session.

## Decision

Use ASP.NET Core Identity/PostgreSQL in the Community Backend. Google sign-in
uses the system browser, Authorization Code with PKCE, exact loopback redirect,
state/nonce and a single-use Backend code. The Backend validates Google identity
and issues short access tokens plus rotating refresh tokens. Store future refresh
credentials with Credential Manager or DPAPI; ship no Desktop client secret.

## Consequences

Account linking, token-family revocation, logout-all, deletion and export become
server workflows. `AccountsEnabled` remains false until this is implemented and
security-tested.
