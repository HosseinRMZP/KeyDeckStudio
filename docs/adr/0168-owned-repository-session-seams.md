# ADR 0168: Owned repository session seams

- Status: Accepted for Phase 2D disabled composition
- Date: 2026-07-28

## Context

The atomic session writer and account security-state reader existed as isolated
unregistered adapters. Future disabled authentication composition needs them to
share the exact owned database lifetime without making either a runtime service.

## Decision

Construct both adapters over the same owned context factory inside
`CommunityIdentityRepositoryComposition` and expose them only through internal
Identity ports. Property access checks the composition lifetime. Captured
adapters also use that lifetime-bound factory, so calls after disposal fail
before a context or connection can be created.

## Consequences

The six composition tests cover seam exposure, direct and captured
post-disposal rejection, idempotent cleanup, unopened ownership and redacted
diagnostics. Persistence grants friend access only to the trusted API
composition and integration tests. No route, dependency-injection registration,
connection opening, response serialization, or UI is added.
