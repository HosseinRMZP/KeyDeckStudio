# ADR 0082: Title- and path-free multi-monitor preview

- Status: Accepted for staged Phase 2C implementation
- Date: 2026-07-23

## Context

The reviewed per-monitor browser plan needs a safe preview before any future
launch. The preview must not leak native display names, window titles, handles
or executable paths, and it must not show a partial plan after topology drift.

## Decision

Add a pure Core projection that first validates the plan against the exact
reviewed monitor-snapshot timestamp. A successful preview exposes only:

- one-based reviewed order;
- user alias when present, otherwise bounded friendly monitor name;
- normalized credential-free `HTTPS` destination;
- closed sequential/parallel policy.

Changed topology or a missing exact monitor returns a closed status and no
partial preview.

## Consequences

- UI may later render safe reviewed facts without touching Win32.
- Raw display device names and execution details stay outside the projection.
- The builder performs no launch, persistence, registration or feature enable.
