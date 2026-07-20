# ADR 0019: Atomic Identity request admission

- Status: Accepted for disabled Community Phase A
- Date: 2026-07-21

## Context

Applying replay registration and rate-limit consumption through separate writes
can leave partial state when the second policy rejects or fails.

## Decision

After startup and request validation pass without side effects, one admission
boundary atomically evaluates replay/idempotency and the operation's rate limit.
Rejected admission changes neither state; accepted admission consumes each once.
Only test-local storage implements this boundary in Phase A.

## Consequences

A future production adapter must provide one transactional or otherwise atomic
implementation. HTTP middleware, distributed storage and hosting remain absent,
and every Community capability stays disabled.
