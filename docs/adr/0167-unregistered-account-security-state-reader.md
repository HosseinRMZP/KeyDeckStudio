# ADR 0167: Unregistered account security-state reader

- Status: Accepted for Phase 2D disabled persistence foundation
- Date: 2026-07-28

## Context

Canonical access-token issuance requires the current account-wide security
version, but the owned adapter had only a fake reader. Placing that port in the
API layer would invert the required persistence dependency direction.

## Decision

Define the narrow reader port inside `KeyDeckStudio.Identity` and add an
internal unregistered EF adapter in persistence. It validates the exact account
ID and cancellation before context creation, performs one no-tracking lookup,
maps only account ID, security version, and update time, and revalidates the
persisted result.

## Consequences

Four focused relational cases cover exact/missing reads, invalid persisted
security versions, invalid IDs, and cancellation. The existing six owned-token
adapter cases still pass against the relocated port. No route, runtime
registration, repository-composition exposure, or UI is added.
