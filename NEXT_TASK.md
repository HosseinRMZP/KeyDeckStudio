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
preserving immediate legacy playback. The sixth adds the inert bounded local
playlist aggregate and optimistic repository contract, and the seventh adds its
unregistered strict additive SQLite adapter. The eighth adds an inert
exact-revision proposal-to-key assignment coordinator and optimistic writer
contract. The latest Build has 0 errors and only `NU1900` warnings from the
unavailable NuGet audit endpoint; all 828 automated tests pass.

## Next user-directed task

Implement the strict unregistered persistence adapter for
`IAutomationPlanBindingWriter`. Persist assignment revision, operation identity,
plan identity/revision and a bounded validated binding snapshot transactionally.
Support exact replay, stale revision and conflicting replay, with strict reload
validation and migration evidence. Keep assignment drafts separate from the
live Phase 1 `Bindings` table; do not register DI, change IPC/UI, execute an
action or enable local media playback.

## Stable handoff evidence

- `PROGRESS.md` contains exact Build/Test results, limitations, and run commands.
- ADRs 0050-0062 record proposal through compiler, local-media, preview,
  gated playback/completion, playlist persistence and inert key assignment
  trust boundaries.
- `ApprovedAutomationPlanCompilerTests` covers 14 safe compilation paths.
- ADRs 0048-0049 describe the local Profile/Layer invariants and implementation.
- `tests/KeyDeckStudio.IntegrationTests/AutomationProfilePersistenceTests.cs`
  covers migration, isolation, lifecycle and revision checks.
- `docs/PHASE1_VERIFICATION_STATUS.md` records the successful real-hardware
  two-layer and restart evidence.
