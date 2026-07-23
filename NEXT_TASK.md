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
unavailable NuGet audit endpoint. The ninth slice adds the unregistered strict
SQLite assignment-draft writer, isolated from live Phase 1 bindings. The tenth
adds strict typed draft reads and explicit Phase 1 versus local-media runtime
compatibility. The eleventh adds an exact-revision, fresh-compilation promotion
coordinator with a closed live-writer seam. The twelfth adds the durable atomic
writer and bounded replay receipts for Phase 1-compatible promotions. End-to-end
repository integration now proves compatible promotion and blocked video
promotion together. The production-disabled workflow facade and its dedicated
false-by-default gate are complete. The additive self-versioned Agent command
is fully bounded and validated while keeping protocol v9; production rejects it
at the disabled gate without repository access. All 861 tests pass.

## Next user-directed task

Add a strict contract-to-domain mapper and an Agent-owned local-workflow command
service that can invoke the existing `LocalAutomationWorkflow` facade only
after the dedicated gate. Keep the production gate false, preserve protocol v9,
do not add a production UI sender, and do not enable media playback. Cover enum
mapping, transient-text non-logging, closed workflow-result mapping, and proof
that disabled requests make zero repository calls.

## Stable handoff evidence

- `PROGRESS.md` contains exact Build/Test results, limitations, and run commands.
- ADRs 0050-0068 record proposal through compiler, local-media, preview,
  gated playback/completion, playlist persistence and inert key assignment
  trust boundaries.
- `ApprovedAutomationPlanCompilerTests` covers 14 safe compilation paths.
- ADRs 0048-0049 describe the local Profile/Layer invariants and implementation.
- `tests/KeyDeckStudio.IntegrationTests/AutomationProfilePersistenceTests.cs`
  covers migration, isolation, lifecycle and revision checks.
- `docs/PHASE1_VERIFICATION_STATUS.md` records the successful real-hardware
  two-layer and restart evidence.
