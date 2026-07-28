# ADR 0165: Owned authenticated access/refresh token pair

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-28

## Context

The owned session bootstrap could safely return a refresh credential, while the
existing access-token work was separate. A future sign-in response must not
return either credential if access issuance, validation, or atomic session
persistence fails.

## Decision

Add a fake-only internal coordinator that obtains the staged refresh lease,
builds the exact proposed session, and asks a narrow issuer for an owned
short-lived access-token lease before persistence. The access lease must match
the exact account and session, expire inside the session, and contain 64-4096
owned bytes.

Only after the existing atomic writer returns `Created` or exact
`AlreadyApplied` does the coordinator commit the refresh lease and transfer
both leases into one owned result. The result supports only length queries and
copying into caller-supplied buffers. Its idempotent disposal clears both
credentials. Every earlier failure disposes both leases; nested cleanup ensures
the refresh credential is still cleared if access-token disposal fails.

## Consequences

Ten focused cases cover successful transfer, dual zeroization, issuer failure,
binding mismatch, writer failure, inactive accounts, cancellation, and
redacted diagnostics. No production access-token adapter, credential generator,
route, runtime registration, serialization response, or UI is added.
