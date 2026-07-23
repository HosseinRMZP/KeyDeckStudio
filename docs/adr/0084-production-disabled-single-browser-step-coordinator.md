# ADR 0084: Production-disabled single browser-step coordinator

- Status: Accepted for staged Phase 2C implementation
- Date: 2026-07-24

## Context

The launch, exact-window discovery and placement ports need one fail-closed
orchestration boundary. Capture timestamps naturally differ between fresh
enumerations, so topology drift cannot be detected by comparing capture time
alone.

## Decision

Add an unregistered Application coordinator whose public construction reads
the false `MultiMonitorAutomation` default. The enabled test seam:

1. validates the plan against its reviewed snapshot;
2. captures current topology and compares exact monitor identities, bounds,
   working areas, DPI and primary state while ignoring capture time and labels;
3. launches one exact reviewed step;
4. discovers exactly one eligible launched-process window;
5. captures and compares topology again;
6. places the one-use window token on the exact target.

Every closed failure stops later ports. Tests use only fakes.

## Consequences

- A monitor change before launch or during window discovery prevents placement.
- A later placement request uses the second fresh snapshot timestamp, so its
  native adapter validates the exact snapshot it receives.
- Whole-plan policy, browser-specific Windows launch and runtime registration
  remain deferred.
