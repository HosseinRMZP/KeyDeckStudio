# ADR 0137: Owned unregistered Google exchange composition

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

The fixed token transport, fixed JWKS source, bounded cache, local verifier and
token-free exchange coordinator were independently reviewed. Their ownership
and exact end-to-end wiring still needed one narrow boundary so a future caller
cannot accidentally omit verification or leak network-handler lifetimes.

## Decision

Add one internal disposable composition that implements the existing
token-free exchange port. It owns the token transport and JWKS source, connects
the source through the bounded single-flight cache and local `RS256` verifier,
then delegates only to the reviewed exchange coordinator.

Injected token and JWKS handlers have explicit borrowed-versus-owned semantics.
The default factory creates separate hardened handlers for the two fixed
endpoints and owns both. Partial construction disposes every resource already
acquired; disposal is idempotent and use afterward is rejected.

## Consequences

Generated test-only RSA keys and two injected fake HTTP handlers prove the
complete code-to-verified-identity path, fresh JWKS reuse, untrusted-signature
rejection, generic source unavailability, explicit handler ownership, failed
construction cleanup and use-after-dispose behavior. No real network request,
route, dependency-injection registration, migration, App/Agent reference or
durable credential is added.
