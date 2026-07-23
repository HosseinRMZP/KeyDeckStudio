# ADR 0091: Expiring runtime-bound Community readiness

- Status: Accepted for Phase 2D disabled foundation
- Date: 2026-07-24

## Context

Deployment configuration cannot prove repository/schema health or that the
configured protected references actually resolved. Treating configured booleans
or reference presence as runtime evidence could make readiness succeed on stale
or unrelated state.

## Decision

Compose effective Identity startup configuration from strict deployment intent
and a separate non-secret runtime evidence snapshot. Evidence is UTC-bound,
expires within five minutes and binds resolved status to the exact configured
opaque references. Mismatched, future, expired, overlong or version-invalid
evidence returns the complete disabled configuration.

The production host supplies only the immutable unavailable evidence. No
resolver, repository, schema adapter, credential, Identity route or background
refresh is registered.

## Consequences

Configuration alone cannot claim readiness. Future dependency probes must
produce fresh exact evidence, and protected values never cross this boundary.
The pure composer can demonstrate the complete prerequisite set in tests while
the executable remains fail-closed.
