# ADR 0128: Single-use provider authorization-attempt state

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

The canonical Google authorization URI does not itself protect callback state,
nonce correlation or the server-owned provider PKCE verifier after the browser
leaves the application. Raw correlation values or verifier bytes must not be
persisted, and callback replay must have one atomic winner.

## Decision

Define provider-neutral server-side attempt state containing canonical SHA-256
base64url hashes of state and nonce, the desktop loopback redirect and S256
challenge, plus an opaque transient-secret lease owned by the attempt for the
provider PKCE verifier. The lease contains no secret bytes and must have the
same owner and lifetime as the attempt.

Attempts live for at most ten minutes. State comparison is fixed-time after
strict validation. Exact ID/hash mismatch returns only `NotFound`; expiry is
exclusive; a successful transition records one consume time and advances the
optimistic revision. Replay returns `AlreadyConsumed`. The store port requires
future implementations to perform compare-and-consume atomically.

## Consequences

Provider callback state can be modeled without plaintext proof values or
provider credentials. No store implementation, migration, route, provider
token exchange or secret-store adapter exists yet.
