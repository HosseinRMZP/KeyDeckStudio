# ADR 0175: Owned disabled authenticated sign-in composition

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29

## Context

The unified email/external sign-in coordinator and the owned authenticated-token
service existed separately. Using them together without a higher owner could
permit an email account read to race repository disposal or leave repository,
signing-key, refresh-hash-key and token-service ownership unclear.

## Decision

Add one internal, unregistered composition that binds the unified coordinator
to the owned token-service composition. A narrow internal adapter uses the same
owned repository for the fresh email account read. One operation gate covers
the complete email or external completion operation and disposal.

The higher composition owns the token service, which continues to own the
repository composition and both non-exporting key handles. Disposal is
idempotent and releases that ownership chain exactly once. Calls after disposal
fail before repository or token work.

## Consequences

Eight generated-key and fake-authentication cases cover both accepted paths,
generic rejection, cancellation, unopened production repository ownership,
exact cleanup, post-disposal rejection and redacted diagnostics.

No protected reference is resolved by this layer. No route, runtime
registration, response serialization, authentication host or UI is added.
