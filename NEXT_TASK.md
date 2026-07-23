# Next task

## Current state

Phase 0 and Phase 1 are accepted. The first five staged Phase 2A slices cover
proposals, disabled preview, explicit approval, unregistered SQLite storage and
a pure compiler into existing safe Phase 1 bindings/actions. The first Phase 2B
slice adds controlled local WAV/MP3/WMA import plus the unregistered audio
resource resolver, the second adds controlled MP4/WebM import, and the third
adds one-active cancellable preview preparation without playback. The fourth
adds an opaque-reference video action and completion-aware WPF host behind a
default-disabled gate. The latest Build has 0 errors and only 9 `NU1900`
warnings from the unavailable NuGet audit endpoint; all 798 automated tests
pass.

## Next user-directed task

Implement a bounded `WaitForMediaCompletion` action for the active local audio
session. Extend the existing audio-player boundary with completion, failure,
replacement, stop and cancellation outcomes without changing the default
immediate `PlayAudioAction` behavior. A wait timeout must stop sequential
execution safely. Keep production registration/UI/IPC behind the disabled local
media gate; do not add monitor targeting, overlays, packages, cloud or network.

## Stable handoff evidence

- `PROGRESS.md` contains exact Build/Test results, limitations, and run commands.
- ADRs 0050-0058 record proposal through compiler, local-media, preview and
  gated video-playback trust boundaries.
- `ApprovedAutomationPlanCompilerTests` covers 12 safe compilation paths.
- ADRs 0048-0049 describe the local Profile/Layer invariants and implementation.
- `tests/KeyDeckStudio.IntegrationTests/AutomationProfilePersistenceTests.cs`
  covers migration, isolation, lifecycle and revision checks.
- `docs/PHASE1_VERIFICATION_STATUS.md` records the successful real-hardware
  two-layer and restart evidence.
