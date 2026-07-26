# ADR 0126: Unregistered access-token issuance admission

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

A correct JWT codec must not decide by itself whether persisted account and
session state authorizes issuance. Issuing directly from caller-provided IDs
would allow suspended accounts, foreign sessions, revoked sessions or stale
security state to receive otherwise valid tokens.

## Decision

Add an unregistered coordinator over explicit account, session and account
security-state snapshots. It admits only an active account, an owned unrevoked
session active at the injected UTC time and an owned current security state.
Malformed, future or inconsistent snapshots fail closed.

The coordinator receives time and unpredictable token IDs through narrow
interfaces. It truncates claims to whole seconds, backdates not-before by 30
seconds and caps expiry at the earlier of 15 minutes or the session expiry.
Issuer, audience and key ID are validated once at composition. The signing
handle is borrowed, not owned, and raw tokens remain redacted from diagnostics.

## Consequences

Token issuance can now be admitted and tested from already-read state without
an HTTP handler or database side effect. A future authentication boundary must
still load current persisted state transactionally enough for its threat model;
no route, runtime registration, credential generation or refresh issuance has
been added.
