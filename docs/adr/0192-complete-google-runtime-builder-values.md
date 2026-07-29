# ADR 0192: Complete Google runtime builder values

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29
- Amends: ADR 0190

## Context

The first activation-intent schema aligned protected references and timeouts but
could not call the final builder. The builder also requires the expected
non-secret Google client ID and the access-token issuer, audience and signing
key ID.

## Decision

Advance the unconsumed activation-intent schema from version one to version two
and require all four remaining values. Version one is rejected rather than
silently defaulted because it is incomplete and was never consumed by
`Program.cs` or any production component.

The expected client ID reuses the exact Google registration validator. Issuer,
audience and signing-key ID reuse the canonical access-token envelope policy.
That policy is extracted into one internal validator used by both the existing
issuance coordinator and the activation intent.

Public-record mutation revalidates these values. The pure admission plan carries
the exact client ID and a validated immutable
`CommunityAccessTokenIssuanceOptions` instance. Diagnostics redact all builder
values.

The activation schema version remains separate from the identity-contract
version embedded in each protected reference. Version-two intent therefore
continues to create current version-one protected references.

## Consequences

Ten additional cases cover required values, version-one rejection, malformed
client IDs, issuer/audience/key bounds, public-record mutation and exact
admission projection. Combined intent/admission coverage passes 64 cases, and
the existing access-token coordinator suite still passes.

The contract remains unconsumed by `Program.cs`. No reference is resolved and
no handler, repository or runtime service is constructed. No route,
registration, response serialization, listener change or UI is added.
