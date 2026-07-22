# Next task

## Current state

Phase 0 and Phase 1 remain accepted. The reviewed `HTTPS` website action is
complete. Release Build passes with 0 errors/0 warnings and all 704 automated
tests pass; see `PROGRESS.md` for exact commands and the offline-audit note.

## Next user-directed task

- After the website-action slice is committed, the next product slice is local
  Profile/Layer modeling and switching. Start with an ADR and inert/domain
  model; do not expose a dead runtime button.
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
