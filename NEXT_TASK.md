# Next task

## Current state

Phase 0 and Phase 1 are accepted. Three Phase 2A slices are complete: inert
proposals, a production-disabled fail-closed preview, and an explicit approved
snapshot with optimistic/idempotent repository contract. Approved snapshots
omit raw prompt text and are revalidated at write/load boundaries. The latest
Build has 0 errors and only 9 `NU1900` warnings from the unavailable NuGet audit
endpoint; all 751 automated tests pass.

## Next user-directed task

Implement the next small Phase 2A vertical slice: an additive SQLite adapter for
`IAutomationPlanRepository`. Add a versioned migration without changing or
rewriting existing Phase 1 tables/data. Store approved typed plans without raw
prompt text, apply optimistic/idempotent writes transactionally, revalidate all
loaded fields, and add migration/restart/corruption tests. Do not register it in
the App or Agent yet; no IPC, runtime execution, generated command, shell, or
network provider.

## Stable handoff evidence

- `PROGRESS.md` contains exact Build/Test results, limitations, and run commands.
- ADRs 0050-0052 record proposal, preview, approval and write boundaries.
- Focused approval/write coverage adds 8 tests.
- ADRs 0048-0049 describe the local Profile/Layer invariants and implementation.
- `tests/KeyDeckStudio.IntegrationTests/AutomationProfilePersistenceTests.cs`
  covers migration, isolation, lifecycle and revision checks.
- `docs/PHASE1_VERIFICATION_STATUS.md` records the successful real-hardware
  two-layer and restart evidence.
