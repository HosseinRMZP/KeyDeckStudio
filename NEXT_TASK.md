# Next task

## Objective

Return to Phase 1 and perform a focused keyboard-navigation audit of Keyboard
Designer at the supported minimum window size; add no new product feature.

## First scope

- Inspect current focus order and UI Automation coverage before editing.
- Verify keyboard-only traversal reaches the device picker, keyboard canvas,
  binding editor actions, trigger controls, and save/delete commands.
- Verify focused controls inside the binding editor scroll into view at
  1366x768.
- Fix only confirmed navigation defects while preserving commands, bindings,
  accessibility names, and the current visual theme.

## Acceptance criteria

- All visible enabled Keyboard Designer controls are reachable by keyboard and
  focused controls are brought into view without a crash.
- No Phase 2+, Community runtime, Driver, elevation or system change is added.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Visual redesign, new actions, localization rewrite, responsive-layout changes,
  and Phase D.
- Driver, certificate, privileged helper or files outside the repository.
