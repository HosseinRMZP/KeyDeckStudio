# ADR 0222: Quick Setup default startup and readiness surface

- Status: Accepted for Phase 1
- Date: 2026-08-01

## Context

The complete supported authoring loop is now inside Quick Setup, but the App
still opens on the technical Dashboard and exposes several overlapping status
messages before the user knows the next required action.

## Decision

Select Quick Setup as the default startup tab. Add one localized readiness
summary derived only from existing App state, with closed states for Agent
unavailable, no visible device, selection pending, no confirmed selection,
capture active, target selected and ready to capture.

The summary starts no work, selects no device, captures no key and saves no
binding. Existing Agent-confirmed selection and bounded capture commands remain
the only mutation paths. Smoke-test entry points may still explicitly select
Keyboard Designer.

## Consequences

- New users land on the shortest working authoring path.
- The next required step is visible without exposing transport detail.
- Dashboard remains available for diagnostics and advanced controls.
