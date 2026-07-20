# ADR 0016: Camera effects use provider sessions

- Status: Accepted for future Camera phases
- Date: 2026-07-20

## Context

OBS filters, local effects, Web Camera Kit and a future virtual camera have
different security, lifetime and output mechanics.

## Decision

Depend on `ICameraEffectProvider`, `ICameraEffectSession`,
`ICameraInputSource`, and `ICameraOutputSink`. Providers return typed effects and
create bounded cancellable sessions. The first planned provider controls
allowlisted OBS filters. No provider is registered in Phase 1.

## Consequences

Resources have explicit disposal and safe failure. A virtual-camera provider
requires a separate installation/Driver decision and cannot be incidental.
