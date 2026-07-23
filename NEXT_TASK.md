# Next task

## Current state

Phase 0 and Phase 1 are accepted. The first five staged Phase 2A slices cover
proposals, disabled preview, explicit approval, unregistered SQLite storage and
a pure compiler into existing safe Phase 1 bindings/actions. The first Phase 2B
slice adds controlled local WAV/MP3/WMA import plus the unregistered audio
resource resolver, the second adds controlled MP4/WebM import, and the third
adds one-active cancellable preview preparation without playback. The latest
Build has 0 errors and only 9 `NU1900` warnings from the unavailable NuGet audit
endpoint; all 785 automated tests pass.

## Next user-directed task

Phase 1 already implements and tests `PlayAudioAction`; do not duplicate that
roadmap item. Implement the smallest reviewed Phase 2B local-video action and
playback-host contract. Accept only validated controlled MP4/WebM paths, define
one-active playback, completion, stop and cancellation semantics, and keep all
production registration/UI/IPC behind an explicit disabled gate. Do not add
monitor targeting, overlays, packages, cloud, shell or network in this slice.

## Stable handoff evidence

- `PROGRESS.md` contains exact Build/Test results, limitations, and run commands.
- ADRs 0050-0057 record proposal through compiler, local-media and preview
  trust
  boundaries.
- `ApprovedAutomationPlanCompilerTests` covers 11 safe compilation paths.
- ADRs 0048-0049 describe the local Profile/Layer invariants and implementation.
- `tests/KeyDeckStudio.IntegrationTests/AutomationProfilePersistenceTests.cs`
  covers migration, isolation, lifecycle and revision checks.
- `docs/PHASE1_VERIFICATION_STATUS.md` records the successful real-hardware
  two-layer and restart evidence.
