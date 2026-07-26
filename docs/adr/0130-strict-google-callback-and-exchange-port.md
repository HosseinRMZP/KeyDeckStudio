# ADR 0130: Strict Google callback and exchange port

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

Provider callbacks are untrusted query input. They must not accept ambiguous
code/error combinations, leak provider details publicly or allow a future
exchange adapter to return Google tokens into the application.

## Decision

Define a normalized Google callback containing one canonical 256-bit state and
exactly one bounded visible-ASCII authorization code or one of three closed
errors. Public mapping exposes only continue, cancelled or failed.

Define an unregistered exchange port receiving a validated consumed Google
attempt plus borrowed disposable code and provider-PKCE buffers. Validation
requires a consumed attempt and exact bounded secret shapes while clearing
temporary copies. The port may return only rejected, unavailable or a verified
provider-neutral identity using canonical issuer
`https://accounts.google.com`; access, refresh and ID tokens cannot appear in
the result.

## Consequences

Callback and exchange boundaries are testable without a network request.
Query parsing, state hashing/consumption coordination, token endpoint HTTP,
JWKS/ID-token verification and all routes remain absent and disabled.
