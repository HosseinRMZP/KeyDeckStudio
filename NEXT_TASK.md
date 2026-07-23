# Next task

## Current state

Phase 0 and Phase 1 are accepted. The Phase 2A proposal boundary and the second
production-disabled preview slice are complete: typed inert plans, deterministic
provider reuse, validation, permission analysis, cancellation, stale-result
rejection and fail-closed UI projection. The latest Build has 0 errors and only
9 `NU1900` warnings from the unavailable NuGet audit endpoint; all 743 automated
tests pass.

## Next user-directed task

Implement the next small Phase 2A vertical slice: an immutable approved-plan
snapshot and optimistic repository contract. Approval must accept only a valid,
fully resolved proposal, omit transient original prompt text, preserve typed
steps/permissions/resource references, and reject stale or conflicting replay.
Keep the repository interface inert in this slice: no SQLite migration, IPC,
runtime execution, generated command, shell, or network provider. Do not rewrite
the large `MainViewModel` or change existing Phase 1 behavior.

## Stable handoff evidence

- `PROGRESS.md` contains exact Build/Test results, limitations, and run commands.
- ADRs 0050-0051 record the proposal and disabled-preview trust boundaries.
- Focused proposal and preview coverage includes 14 tests.
- ADRs 0048-0049 describe the local Profile/Layer invariants and implementation.
- `tests/KeyDeckStudio.IntegrationTests/AutomationProfilePersistenceTests.cs`
  covers migration, isolation, lifecycle and revision checks.
- `docs/PHASE1_VERIFICATION_STATUS.md` records the successful real-hardware
  two-layer and restart evidence.
