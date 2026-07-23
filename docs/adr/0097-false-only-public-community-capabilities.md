# ADR 0097: False-only public Community capabilities

- Status: Accepted for Phase 2D disabled foundation
- Date: 2026-07-24
- Supersedes: ADR 0093 endpoint count

## Context

A future Desktop client needs a versioned way to discover whether account
features exist without probing authorization routes or receiving internal
startup-block reasons.

## Decision

Add `GET /v1/capabilities` to the exact startup manifest. Its immutable document
contains schema version one and four booleans: Accounts, Google sign-in, email
sign-in and Creator Profiles. Every value is hard-coded false; configuration or
runtime evidence cannot change the document.

The response contains no origin, dependency, blocked reason, provider metadata,
account state, token or credential reference. App and Agent do not call it.

## Consequences

Clients can later distinguish a disabled server contract without route probing.
Any capability becoming true requires a new implementation decision, readiness
proof and endpoint/security tests; it cannot be enabled by deployment input.
