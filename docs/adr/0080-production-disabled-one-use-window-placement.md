# ADR 0080: Production-disabled one-use Windows placement

> The one-entry token-registry detail is superseded by ADR 0086.

- Status: Accepted for staged Phase 2C implementation
- Date: 2026-07-23

## Context

The placement validator has no side effects. A Windows adapter must prevent
reusing stale native handles, avoid focus stealing, preserve the production
gate and report platform failures without returning Win32 details.

## Decision

Add an unregistered `IWindowPlacementExecutor` implementation that shares the
one-entry token registry with its discovery instance. Production construction
reads `MultiMonitorAutomationEnabled=false`.

After fresh pure validation and a cancellation check, the adapter atomically
consumes the selected token, rechecks `IsWindow`, applies the bounded
physical-pixel rectangle through `SetWindowPos` using no-activate/no-z-order
flags, and requests maximization only after successful movement. The token is
one-use even on native failure. Closed results distinguish disabled, stale
topology, missing monitor, invalid bounds, expired token, unavailable window,
move failure and maximize failure.

Tests use a native-call fake; no real window is moved.

## Consequences

- Production creates no placement side effect while the gate remains false.
- A stale or replayed token cannot target a later window.
- Native error text, handles and captions do not cross the adapter boundary.
