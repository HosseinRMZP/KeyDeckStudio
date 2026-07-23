# ADR 0081: Inert reviewed multi-monitor browser plan

- Status: Accepted for staged Phase 2C implementation
- Date: 2026-07-23

## Context

Opening a different website on each display must preserve the exact topology
the user reviewed. A plan must not accept unsafe URLs, duplicate targets,
unbounded fan-out or silent fallback when a display disappears.

## Decision

Add a Core-only immutable plan containing one through four steps. Each step has
a non-empty ID, one exact `DisplayMonitorTarget` and one URL normalized by the
existing credential-free `HTTPS` policy. Step IDs and monitor IDs must be
unique. The only execution policies are sequential and parallel.

The plan records the exact UTC monitor-snapshot timestamp reviewed by the
caller. Pure validation rejects a changed timestamp or any missing exact
monitor. Duplicate targets and malformed plans cannot be constructed.

This contract launches no browser, stores no path, registers no runtime
service, and does not enable `MultiMonitorAutomation`.

## Consequences

- A reviewed plan cannot silently move a destination to another display.
- URL safety remains shared with the existing Phase 1 website action.
- Browser/process isolation, launch receipts, placement orchestration and UI
  remain separate later slices.
