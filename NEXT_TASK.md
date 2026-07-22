# Next task

## Current state

Phase 0 and Phase 1 remain accepted. The reviewed `HTTPS` website action and
the inert `AutomationProfile`/`AutomationLayer` Core model are complete. Online
NuGet audit and Release Build pass with 0 errors/0 warnings, and all 717
automated tests pass; see `PROGRESS.md` for exact commands.

## Next user-directed task

- Continue local Profile/Layer support at the persistence boundary. Add a
  reviewed SQLite schema/migration and repository contract that places all
  legacy bindings into one default local profile/layer without losing IDs,
  triggers or actions.
- Keep switching out of the UI until persistence, protocol, Agent atomic
  selection and old-layer action-queue invalidation work end to end.
- Before implementation, compare the requested work with `AGENTS.md`, the ADRs,
  and the existing Phase 1 non-exclusive input boundary.
- Keep Phase 2+ or Community runtime behavior disabled until its documented
  gate is explicitly authorized and satisfied.
- If a request requires exclusive per-device key suppression, treat it as a
  separately reviewed Driver phase; never build or install a Driver incidentally.

## Stable handoff evidence

- `PROGRESS.md` contains the final results, limitations, important files, and
  App/Agent commands.
- `docs/PHASE1_VERIFICATION_STATUS.md` contains automated and real-hardware
  acceptance evidence.
- The portable output is repository-local at
  `.artifacts/publish/phase1-x64` and is intentionally ignored by Git.
