# Next task

## Current state

Phase 0 and Phase 1 are accepted. The first five staged Phase 2A slices cover
proposals, disabled preview, explicit approval, unregistered SQLite storage and
a pure compiler into existing safe Phase 1 bindings/actions. The first Phase 2B
slice adds controlled local WAV/MP3/WMA import plus the unregistered audio
resource resolver, the second adds controlled MP4/WebM import, and the third
adds one-active cancellable preview preparation without playback. The fourth
adds an opaque-reference video action and completion-aware WPF host behind a
default-disabled gate, and the fifth adds a bounded audio-completion wait while
preserving immediate legacy playback. The latest Build has 0 errors and only 9
`NU1900` warnings from the unavailable NuGet audit endpoint; all 807 automated
tests pass.

## Next user-directed task

The existing flat sequence already provides bounded sequential stop-on-failure
execution, so do not duplicate that roadmap item. Implement an inert local
playlist aggregate and repository contract over opaque `aud_`/`vid_` references.
Cover bounded names/items, create, rename, ordered add/remove/reorder, duplicate
operation replay and optimistic revision conflict. Do not add database storage,
runtime playback, UI, IPC, packages, cloud or network in the first slice.

## Stable handoff evidence

- `PROGRESS.md` contains exact Build/Test results, limitations, and run commands.
- ADRs 0050-0059 record proposal through compiler, local-media, preview and
  gated playback/completion trust boundaries.
- `ApprovedAutomationPlanCompilerTests` covers 14 safe compilation paths.
- ADRs 0048-0049 describe the local Profile/Layer invariants and implementation.
- `tests/KeyDeckStudio.IntegrationTests/AutomationProfilePersistenceTests.cs`
  covers migration, isolation, lifecycle and revision checks.
- `docs/PHASE1_VERIFICATION_STATUS.md` records the successful real-hardware
  two-layer and restart evidence.
