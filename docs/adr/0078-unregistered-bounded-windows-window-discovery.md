# ADR 0078: Unregistered bounded Windows window discovery

> The one-entry token-registry detail is superseded by ADR 0086.

- Status: Accepted for staged Phase 2C implementation
- Date: 2026-07-23

## Context

The exact selection contract needs a Windows implementation that waits for a
newly launched application's top-level window without blocking indefinitely,
collecting captions or leaking a reusable native handle.

## Decision

Add an unregistered Windows adapter that polls fresh `EnumWindows` snapshots at
100-millisecond intervals within the request's validated timeout. Before each
enumeration it rechecks PID plus process start instant. The callback collects
only handle-local eligibility flags and is capped at 64 process-owned
candidates. DWM lookup failure marks a candidate ineligible.

The coordinator maps native handles to random per-discovery `wnd_` tokens and
retains at most the one selected handle in an internal registry. `Ambiguous`
returns immediately, `NotFound` returns at the exact bounded deadline and
cancellation stops polling. Titles and window text are never queried.

The adapter remains unregistered and exposes no launch or placement operation.

## Consequences

- Slow application startup is handled without blocking the UI thread.
- PID reuse, stale tokens, ambiguity and native metadata failures fail closed.
- A later placement adapter can consume the bounded internal token registry
  without exposing `HWND` to Core, persistence or IPC.
