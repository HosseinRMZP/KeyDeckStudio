# ADR 0141: Owned Google authorization-attempt preparation

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

The authorization URI builder and callback flow previously required callers to
assemble provider state manually. That would permit accidental reuse or
exposure of the state, OpenID nonce, provider PKCE verifier, or browser
correlation reference.

## Decision

Add one internal, unregistered preparation coordinator to the owned callback
composition. It obtains six independent entropy fills: opaque attempt and lease
IDs plus 256-bit state, nonce, provider verifier, and browser correlation
values. Production entropy uses `RandomNumberGenerator.Fill`; entropy and time
remain injectable for deterministic tests.

The coordinator derives the provider `S256` challenge, stores only state and
nonce hashes, and atomically inserts the attempt, verifier, and hashed browser
reference into the bounded in-memory store. Temporary byte buffers are cleared
on every outcome. Its owned result exposes only the canonical authorization URI
and a disposable browser-correlation reference. The provider verifier and raw
browser reference never enter the URI or diagnostics.

Invalid inputs, repeated proof entropy, clock errors, entropy failures, or store
rejection fail without a partial insertion. A disposed store or flow rejects
use explicitly.

## Consequences

Focused tests cover exact derivation and storage, redaction and disposal,
invalid input, repeated entropy, entropy and clock failure, duplicate atomicity,
disposed state, and the generated-attempt-to-verified-callback path using fake
HTTP and generated keys. No HTTP cookie, route, real request, runtime
registration, migration, App/Agent reference, or durable credential is added.
