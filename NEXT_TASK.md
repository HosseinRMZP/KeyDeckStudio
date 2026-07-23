# Next task

## Current state

Phase 0 and Phase 1 remain accepted. Local Profile/Layer support is implemented
end to end: migration, repository, IPC v9, Agent-owned atomic switching,
old-queue invalidation and working bilingual UI. Release Build passes with
0 errors/0 warnings and all 726 automated tests pass.

## Next user-directed task

Perform the final real-hardware Profile/Layer check with the already identified
extra keyboard:

1. In the default layer, bind one physical key to action A.
2. Create and activate a second layer, then bind the same physical key to a
   visibly different action B.
3. Confirm each layer runs only its own action and that switching while an
   action is queued does not run work from the previous layer.
4. Restart App/Agent and confirm the selected profile, active layer and both
   bindings persist.

If this passes, record the evidence in `docs/PHASE1_VERIFICATION_STATUS.md`.
After that, choose a new explicitly scoped product slice; do not start a Driver,
exclusive suppression, Community runtime or another Phase 2+ feature implicitly.

## Stable handoff evidence

- `PROGRESS.md` contains exact Build/Test results and run commands.
- ADRs 0048-0049 describe the local Profile/Layer invariants and implementation.
- `tests/KeyDeckStudio.IntegrationTests/AutomationProfilePersistenceTests.cs`
  covers migration, isolation, lifecycle and revision checks.
