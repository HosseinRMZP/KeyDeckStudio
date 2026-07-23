# ADR 0079: Inert exact window placement validation

- Status: Accepted for staged Phase 2C implementation
- Date: 2026-07-23

## Context

A selected window token and monitor ID are insufficient for safe movement if
the user-reviewed topology has changed or custom coordinates extend onto
another display. Placement modes also need a closed representation before any
native side effect is introduced.

## Decision

Define a placement request with a caller-owned operation ID, ephemeral selected
window token, exact no-fallback monitor target, exact reviewed snapshot
timestamp and one of three modes: `Maximized`, `WorkingArea` or `CustomBounds`.
Custom bounds are physical pixels and must be wholly contained by the current
target working area.

The pure validator first requires the exact snapshot timestamp, then resolves
the exact monitor, then derives and bounds-checks effective geometry. Stale
topology, missing monitor and out-of-area bounds return separate closed failure
states. No native placement port or implementation is added in this slice.

## Consequences

- Topology changes require review again rather than moving to a new layout.
- Custom bounds cannot straddle or escape the reviewed monitor working area.
- Placement adapters receive one fully derived rectangle plus an explicit
  maximize decision.
