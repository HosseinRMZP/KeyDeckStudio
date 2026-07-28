# ADR 0169: CSPRNG keyed refresh-credential lease

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-28

## Context

The owned refresh lease had only fake factories. A future session needs an
unpredictable raw refresh credential while persistence receives only a
one-way, server-keyed representation.

## Decision

Add an internal non-exporting 32-byte HMAC-SHA256 key handle and an unregistered
lease factory. Each call uses the platform CSPRNG for 48 raw credential bytes
and three independent opaque IDs. Only the 64-character hexadecimal
HMAC-SHA256 result enters bootstrap material. Session and refresh expiry remain
fixed at 30 and 29 days.

Temporary hashes and key copies are zeroed. Lease disposal clears raw
credential bytes; finalizers provide a last-resort clear for abandoned raw
credentials and hash-key handles. Key construction accepts only an owned exact
32-byte protected payload.

## Consequences

Ten generated-material cases cover exact keyed hashing, uniqueness, disposal,
disposed keys, rejected key lengths, invalid input, cancellation and redacted
diagnostics. No protected-reference resolution, secret-store registration,
key rotation, route, response serialization, or UI is added.
