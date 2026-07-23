# Next task

## Current state

Phase 0 and Phase 1 are accepted. Four Phase 2A slices are complete: inert
proposals, production-disabled preview, explicit approved snapshots, and an
unregistered additive SQLite adapter. Raw prompts are not persisted; writes are
transactional and optimistic, corrupt rows fail closed, restart/migration are
covered. The latest Build has 0 errors and only 9 `NU1900` warnings from the
unavailable NuGet audit endpoint; all 755 automated tests pass.

## Next user-directed task

Implement the next small Phase 2A vertical slice: a pure compiler from a valid
`ApprovedAutomationPlan` to existing allowlisted Phase 1 binding/actions. Support
only the currently modeled Press trigger and sequential Notepad/application/
audio/text steps. Resolve opaque application/media IDs through a bounded local
resource-resolver contract; never accept provider-authored paths. Reject missing,
unsupported or stale resources. Add no persistence registration, IPC, process
launch, media playback, generated command, shell, or network provider.

## Stable handoff evidence

- `PROGRESS.md` contains exact Build/Test results, limitations, and run commands.
- ADRs 0050-0053 record proposal, preview, approval, write and SQLite boundaries.
- `AutomationPlanPersistenceTests` covers migration, restart, replay and corrupt
  data with 4 focused tests.
- ADRs 0048-0049 describe the local Profile/Layer invariants and implementation.
- `tests/KeyDeckStudio.IntegrationTests/AutomationProfilePersistenceTests.cs`
  covers migration, isolation, lifecycle and revision checks.
- `docs/PHASE1_VERIFICATION_STATUS.md` records the successful real-hardware
  two-layer and restart evidence.
