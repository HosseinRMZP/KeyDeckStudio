# ADR 0206: Value-free Google runtime audit envelope

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29
- Depends on: ADR 0199

## Context

The generic Identity completion audit includes an opaque request ID. The
authenticated Google runtime activation checklist requires a smaller boundary
that cannot accidentally retain browser, credential, identity, network or
secret material before any deployment sink is selected.

## Decision

Add an internal version-one Google runtime audit event containing exactly:

- category: readiness admission, runtime startup, runtime shutdown,
  authorization preparation or callback completion;
- normalized outcome: accepted, rejected, failed, timed out or cancelled; and
- UTC occurrence time.

The event has no request ID, correlation value or extensible property bag. A
reflection test rejects identifier, correlation, request, query, cookie, code,
token, email, secret, connection, address, host, path and argument fields.

Add one internal unregistered writer over a sink port. Events must be current
version, defined enums, UTC, not future-dated and no older than five minutes.
Sink observation is bounded to at most 500 ms. No retry, queue, background
task, disk fallback or logging is permitted. Caller cancellation propagates;
invalid input, sink exception and internal timeout return the same singleton
unavailable result.

Any future pre-transition integration must fail closed when delivery is
unavailable. Post-transition audit behavior requires a separate decision
because an already committed security transition cannot be rolled back safely.

## Consequences

Thirteen fake-sink cases cover all categories, invalid enums/version/time,
sink failure, timeout without retry, caller cancellation, exact field shape,
bounds and redacted diagnostics.

No sink backend, retention, access control, registration or runtime integration
is selected. The unavailable result alone does not authorize a caller to
continue.

No file/database/network write, production log, runtime registration, route,
listener, response serialization, Driver or UI is added.
