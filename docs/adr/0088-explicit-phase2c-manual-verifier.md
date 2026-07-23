# ADR 0088: Explicit Phase 2C manual verifier

- Status: Accepted for user-approved Phase 2C verification
- Date: 2026-07-24

## Context

Phase 2C remains disabled and unregistered in the App/Agent. Real monitor,
browser-process and window-placement behavior still needs evidence without
turning future behavior on for normal users or persisting machine-local paths.

## Decision

Add a repository-local console verifier and PowerShell entry point. The tool:

- is not referenced or launched by the App or Agent;
- discovers current monitors and an allowlisted installed browser;
- constructs an in-memory reviewed plan with a distinct `example.com` URL per
  active monitor;
- prints only the safe preview by default;
- requires the explicit `--execute-reviewed-plan` switch before launch;
- enables internal Phase 2C seams only inside its process;
- stores no browser path, monitor identity, plan or result;
- supports at most four monitors and uses no elevation.

Friend-assembly access is limited to this named verifier. Production feature
defaults remain false.

## Consequences

- Automated builds can keep the manual path from rotting without enabling it.
- A user must deliberately run the execution form and visually confirm window
  placement on real hardware.
- Browser handoff to an existing process may still fail closed at exact window
  discovery; closing existing browser windows is part of the diagnostic retry.
