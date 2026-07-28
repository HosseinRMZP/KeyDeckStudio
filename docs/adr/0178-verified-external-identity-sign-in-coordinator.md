# ADR 0178: Verified external-identity sign-in coordinator

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29

## Context

A verified provider-neutral external identity could reach the atomic repository,
and an accepted create-or-link result could reach the owned authenticated
sign-in composition, but no boundary safely joined those operations. Blindly
proposing a new account for an already-linked identity would produce the wrong
linking decision.

## Decision

Add one internal, unregistered coordinator. It first reads the exact identity
link. Existing identities require a fresh matching active-account snapshot and
reuse the existing link ID in a validated atomic command. New identities use
two independent opaque IDs from an injected fake-only material source.

Only a fully validated `Allowed` or `AlreadyLinked` result with the exact active
account, matching link and authentication timeline reaches the common owned
sign-in completion port. Invalid input, missing or foreign state, closed
repository outcomes, malformed success and dependency failure all return the
same internal failed completion. Caller cancellation propagates.

## Consequences

Thirteen fake-only cases cover new and existing identities, exact forwarding,
closed repository decisions, missing state, malformed material and success,
dependency failures, cancellation and invalid input.

The owned authenticated sign-in composition implements only the new internal
completion port. No Google callback host, route, runtime registration, response
serialization or UI is added.
