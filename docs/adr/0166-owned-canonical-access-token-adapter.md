# ADR 0166: Owned canonical access-token adapter

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-28

## Context

The owned token-pair coordinator used only a fake access issuer even though the
canonical ES256 issuance coordinator already existed. Its immutable compact
token output needed a narrow bridge into the new clearable ownership contract.

## Decision

Add an internal unregistered adapter over the canonical coordinator, a bounded
account-security-state reader, and one exact expected issuance instant. It
requires the matching security state, invokes existing claim admission and
ES256 signing, copies UTF-8 output into an owned clearable buffer, and bounds
lease expiry by both the 15-minute access-token lifetime and session expiry.
Temporary encoded bytes are zeroed immediately.

## Consequences

Six generated-key tests prove canonical validation, session-bounded expiry,
missing/foreign security-state rejection, disposed signing failure,
pre-cancellation, and post-disposal inaccessibility. The adapter remains
unregistered. No production security-state reader, route, response serializer,
credential store, or UI is added.
