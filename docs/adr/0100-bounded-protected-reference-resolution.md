# ADR 0100: Bounded protected-reference resolution

- Status: Accepted for Phase 2D disabled persistence foundation
- Date: 2026-07-24

## Context

The strict persistence intent carries only an opaque reference. A future
deployment adapter needs a memory-ownership and timeout boundary before any
real secret store or PostgreSQL provider can be considered.

## Decision

Define an async protected-reference resolver returning an owned secret buffer
of 1-4096 bytes. The buffer clones its input, never exposes its internal array,
redacts diagnostics and clears its private copy on dispose or finalization.

A bounded wrapper validates the opaque reference before calling an adapter,
requires a positive timeout no longer than five seconds, propagates caller
cancellation, maps timeout/adapter failure to unavailable and disposes any
secret returned after the timeout. Production exposes only a stateless null
resolver and does not register or invoke this boundary.

## Consequences

Future secret-store integration has explicit cancellation, lifetime and
redaction rules. No real reference is resolved, and no provider, connection,
migration, endpoint or readiness signal is added.
