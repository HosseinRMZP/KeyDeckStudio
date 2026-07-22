# Next task

## Current state

Phase 0 and Phase 1 are accepted, fully handed off, and have no pending
implementation step. Release Build, all 689 automated tests, and the portable
x64 App/Agent smoke pass. The working tree must remain clean.

## Next user-directed task

- Wait for an explicit product priority from the user; do not automatically
  begin a new feature phase.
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
