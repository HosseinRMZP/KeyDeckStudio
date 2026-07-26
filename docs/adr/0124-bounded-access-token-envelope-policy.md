# ADR 0124: Bounded access-token envelope policy

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

The existing account/session model and ES256 primitive did not define which
claims a future access token may carry or how current server state invalidates
it. Leaving those choices to a future HTTP handler would create inconsistent
issuer, audience, lifetime and revocation behavior.

## Decision

Define one versioned access-token envelope containing only the exact HTTPS
issuer and audience, opaque account/session/token IDs, account security
version, whole-second UTC issuance/not-before/expiry and a bounded ASCII key
ID. Lifetime is positive and at most 15 minutes. Not-before may be backdated by
at most 30 seconds and expiry is exclusive.

Validation compares issuer, audience and key ID exactly, checks time boundaries
and requires the current account security version. Diagnostics redact opaque
IDs and key selection. The contract remains pure: it serializes no JWT, signs
nothing and has no runtime registration or route.

## Consequences

Future token issuance and authentication can share one fail-closed claim
policy. Refresh-token rotation, session existence/revocation reads and HTTP
authorization remain separate responsibilities.
