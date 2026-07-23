# ADR 0075: Inert exact monitor target contracts

- Status: Accepted for staged Phase 2C implementation
- Date: 2026-07-23

## Context

Multi-monitor actions must not persist volatile monitor handles or silently
fall back to the primary display when the intended hardware is absent. Windows
virtual-desktop coordinates may be negative, display topology changes at
runtime, and raw device paths should not enter ordinary plans or diagnostics.

## Decision

Add immutable Core contracts for a bounded current-session monitor snapshot,
physical-pixel bounds and working area, effective DPI, one primary display and
an opaque `mon_` plus SHA-256 identity. Exact targets carry only that opaque ID
and the first closed missing-monitor policy, `StopPlan`.

Resolution performs an ordinal exact-ID match and never substitutes another
display. The Application project exposes only an asynchronous discovery port.
The new `MultiMonitorAutomation` feature flag defaults to false. No Windows
adapter, persistence, UI, process launch or placement behavior is registered in
this slice.

## Consequences

- Later adapters must derive canonical IDs without exposing raw device paths.
- Duplicate identities, invalid geometry, multiple/no primary displays and
  unsupported fallback policies fail closed.
- A disconnected target stops its future plan rather than moving a window to
  an unintended monitor.
