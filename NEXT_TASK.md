# Next task

## Current state

Phase 0 and Phase 1 are accepted. The first Phase 2A proposal-only slice is also
complete outside the UI/runtime: typed inert plan models, a provider-neutral
boundary, reuse of the existing deterministic parser, permission derivation,
validation, and missing-information handling. The latest Build has 0 errors
and only 9 `NU1900` warnings from the unavailable NuGet audit endpoint; all 736
automated tests pass.

## Next user-directed task

Implement the next small Phase 2A vertical slice: a feature-gated Automation
Composer preview that calls `IAutomationPlanProvider`, validates the returned
proposal, and shows typed steps, permissions, warnings, confidence, and missing
information. It must remain preview-only: no persistence, IPC, action execution,
generated code, shell command, provider-authored path, or network provider.
Reuse the existing Smart Action parsing surface where practical and do not
rewrite the large `MainViewModel` or change existing Phase 1 behavior.

## Stable handoff evidence

- `PROGRESS.md` contains exact Build/Test results, limitations, and run commands.
- ADR 0050 records the proposal-only trust boundary.
- `AutomationPlanProviderTests` covers the first slice with 8 focused tests.
- ADRs 0048-0049 describe the local Profile/Layer invariants and implementation.
- `tests/KeyDeckStudio.IntegrationTests/AutomationProfilePersistenceTests.cs`
  covers migration, isolation, lifecycle and revision checks.
- `docs/PHASE1_VERIFICATION_STATUS.md` records the successful real-hardware
  two-layer and restart evidence.
