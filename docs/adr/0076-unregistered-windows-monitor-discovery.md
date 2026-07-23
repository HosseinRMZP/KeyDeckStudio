# ADR 0076: Unregistered Windows monitor discovery

- Status: Accepted for staged Phase 2C implementation
- Date: 2026-07-23

## Context

The platform-neutral monitor contracts need a Windows adapter, but native
monitor handles and `DISPLAY` numbers are current-session values rather than
durable identities. Native device-interface strings may also reveal local
hardware topology and must not escape the adapter.

## Decision

Add an unregistered Windows discovery adapter. A bounded
`EnumDisplayMonitors` callback copies monitor/work rectangles, primary state,
effective DPI and the current GDI device name. Bounded `EnumDisplayDevices`
lookups obtain the monitor interface identity and friendly label.

The raw interface identity is normalized and hashed with a versioned SHA-256
domain separator into the Core `mon_` ID. Mapping is separated from native
enumeration for deterministic tests. Every capture reads fresh topology,
duplicate identities fail closed, cancellation is checked before and after
enumeration, and DPI safely falls back to 96 only when Windows cannot report an
effective value.

The adapter is not registered by either production composition root and does
not log or return the raw identity.

## Consequences

- Current topology can be refreshed without caching volatile monitor handles.
- Hardware that exposes indistinguishable identities is rejected instead of
  being silently assigned by display number.
- No window is launched, detected or moved by this slice.
