# Next task

## Current state

Phase 0 and Phase 1 are accepted. The first five staged Phase 2A slices cover
proposals, disabled preview, explicit approval, unregistered SQLite storage and
a pure compiler into existing safe Phase 1 bindings/actions. The first Phase 2B
slice adds controlled local WAV/MP3/WMA import plus the unregistered audio
resource resolver, and the second adds controlled MP4/WebM import. The latest
Build has 0 errors and only 9 `NU1900` warnings from the unavailable NuGet audit
endpoint; all 777 automated tests pass.

## Next user-directed task

Implement the next small Phase 2B vertical slice: an inert local media-preview
contract and coordinator. It may expose validated catalog metadata and a
controlled read-only local path for a future UI consumer, with cancellation,
stale-content handling and one-active-preview lifecycle. Do not start playback,
decode media, register production UI/IPC, or add thumbnails, codecs, cloud,
shell or network.

## Stable handoff evidence

- `PROGRESS.md` contains exact Build/Test results, limitations, and run commands.
- ADRs 0050-0056 record proposal through compiler and local-media trust
  boundaries.
- `ApprovedAutomationPlanCompilerTests` covers 11 safe compilation paths.
- ADRs 0048-0049 describe the local Profile/Layer invariants and implementation.
- `tests/KeyDeckStudio.IntegrationTests/AutomationProfilePersistenceTests.cs`
  covers migration, isolation, lifecycle and revision checks.
- `docs/PHASE1_VERIFICATION_STATUS.md` records the successful real-hardware
  two-layer and restart evidence.
