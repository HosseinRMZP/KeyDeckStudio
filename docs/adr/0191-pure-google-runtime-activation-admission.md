# ADR 0191: Pure Google runtime activation admission

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29

## Context

The disabled activation intent was independently valid but could disagree with
the existing identity capability and PostgreSQL persistence configurations.
Constructing runtime resources before aligning those surfaces could resolve the
wrong reference or enable only part of the required capability chain.

## Decision

Add one internal pure activation-admission policy. It requires all four account,
token, external-provider and callback flags, a valid non-loopback public HTTPS
origin, a configured valid PostgreSQL persistence intent, and a configured
activation intent.

Provider-registration and signing references must exactly match the identity
capability configuration. The connection reference must exactly match the
persistence intent. The refresh-hash reference remains distinct and is
revalidated. Any malformed or mismatched input returns the same singleton
disabled plan with no internal reason.

Repository and migration readiness claims remain separate runtime evidence;
configuration admission neither requires nor manufactures them. An admissible
plan carries only the already-validated non-secret inputs and grants no runtime
or route authority.

## Consequences

Sixteen focused cases cover exact admission, every flag, all shared-reference
matches, malformed intent and persistence, invalid public origins, missing
capability references, readiness separation and redacted diagnostics. Combined
intent/admission coverage passes 54 cases.

The policy is internal and has no production consumer. It resolves no
reference and constructs no handler, repository or runtime service. No
`Program.cs` change, route, registration, response serialization, listener
change or UI is added.

Final construction still lacks reviewed non-secret configuration for the
expected Google client ID and access-token issuer, audience and key ID. Those
values must be added and aligned before runtime ownership can be designed.
