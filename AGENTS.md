# Repository working agreement

These rules apply to humans and coding agents working in KeyDeck Studio.

## Scope and safety

- Read the relevant files in `docs/adr/` before changing architecture. Add or supersede an ADR when a durable decision changes.
- This repository currently implements only Phase 0 and Phase 1. Keep Phase 2+ behavior behind an explicit disabled feature or out of the UI.
- Do not create, build, install, test, or prototype a kernel/HID filter Driver unless the user gives a new, explicit instruction. Never install a Driver or certificate as an incidental test step.
- Do not require elevation for the App or Agent. Isolate any future privileged helper behind a separately reviewed boundary.
- Do not modify files outside the repository. Verification data belongs under `.artifacts/` by setting `KEYDECKSTUDIO_DATA_ROOT`.
- Treat imported/community content, media, URLs, process arguments, and AI text as untrusted input.

## Change discipline

- Preserve dependency direction: Core has no WPF, EF Core, or Win32 dependency; platform and persistence implementations sit behind Application contracts.
- Do not change public APIs or persisted/wire formats without a compatibility reason, versioning, tests, and documentation.
- Add or update focused tests for every behavior change. Run restore/build/test appropriate to the change and report the exact result.
- Keep compiler/analyzer warnings actionable. Do not broadly suppress a warning to hide a local defect.
- Do not add secrets, passwords, API keys, tokens, personal device paths, generated databases, logs, or user profiles to Git.
- Use issue-style TODOs that state the missing behavior and why it is deferred; do not leave ambiguous placeholders.
- Avoid unrelated formatting or cleanup in a task-scoped change, and preserve user changes already present in the worktree.

## Windows input and UI rules

- Keep Raw Input/window callbacks bounded: normalize, enqueue, and return. Never perform file, network, process, database, or action execution work in a callback.
- Bound input and action queues. Define overflow behavior and test it.
- Never block the WPF UI thread with I/O or long CPU work. Marshal only the minimal state update to the dispatcher.
- Preserve scan code, virtual key, extended flag, originating-device identity, modifier state, and repeat information through normalization.
- `NonExclusivePerDevice` is the Phase 1 mode. Never claim its keys are blocked from the foreground application.
- Ignore program-injected input for trigger recursion wherever injection is later introduced.
- The emergency chord remains recognizable while Disabled. One chord edge toggles Enabled/Paused to Disabled, or Disabled to Enabled; key repeat must not toggle it repeatedly.

## Security and privacy rules

- Do not store raw typing history or typed text. Log only the minimum normalized metadata required for diagnostics, with sensitive values redacted.
- Restrict per-user Named Pipes to the current Windows user SID and validate every message, length, protocol version, and state transition.
- Keep executable path and argument vectors separate. Never construct shell commands through string concatenation.
- Store secret references, not plaintext secrets; use Windows Credential Manager or DPAPI when secret support is added.
- Give every network operation an explicit timeout, cancellation path, redirect policy, and HTTPS requirement for remote services.
- Validate persisted data again on load. A local database is input, not a trust boundary.
- Pack parsing must remain inert: no execution, plugin loading, shell/PowerShell, external file reads, or network access during inspection.

## Definition of done

A change is complete only when its behavior is implemented (not represented by a dead button), relevant automated tests pass, documentation reflects important user-visible limitations, and manual-only hardware checks are called out. Do not state that Phase 1 is accepted until the two-keyboard test in `docs/MANUAL_TEST_PHASE1.md` has been performed on real hardware.
