# ADR 0125: Canonical ES256 access-token codec

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-27

## Context

The reviewed envelope policy and owned ES256 handle still did not prove a safe
compact-token representation. A permissive general JWT surface could admit
algorithm substitution, duplicate/unknown claims, non-canonical encodings or
unbounded input.

## Decision

Add an unregistered codec for one canonical compact JWT shape. The protected
header is exactly `alg=ES256`, bounded `kid` and `typ=JWT`. The payload contains
only `ver`, `iss`, `aud`, `sub`, `sid`, `sv`, `jti`, `iat`, `nbf` and `exp` in
fixed order and representation. Compact tokens are capped at 4096 characters;
decoded components and the existing signing input remain independently
bounded. Base64url and JSON must round-trip canonically.

Validation parses the protected header, verifies the fixed-width ES256
signature, then parses claims and applies the shared envelope policy. Token and
claim diagnostics are redacted. No token is logged, stored, returned over HTTP
or accepted by App/Agent.

## Consequences

Forgery, different signing keys, expiry, wrong issuer/audience/key ID and stale
security versions fail closed in focused tests. Production session lookup,
key rotation, refresh issuance and OAuth routes are still intentionally absent.
