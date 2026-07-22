# Next task

## Objective

Return to Phase 1 and perform a focused command-state audit of the Keyboard
Designer binding editor; add no new product feature.

## First scope

- Verify action, sequence, capture, save, clear, and delete controls have correct
  enabled states before and after selecting a key/device.
- Verify invalid typed text and delay values fail closed with useful status and
  that sequence limits update command states deterministically.
- Recheck that deleting one selected binding requires one command invocation and
  leaves no stale editor state.
- Fix only confirmed command-state defects; do not open file pickers or execute
  an assigned action during automated verification.

## Acceptance criteria

- Binding-editor controls never present an enabled dead action, invalid input
  fails closed, and save/delete state follows the current selection.
- No Phase 2+, Community runtime, Driver, elevation or system change is added.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Visual redesign, new actions, file-picker automation, navigation/layout
  changes, and Phase D.
- Driver, certificate, privileged helper or files outside the repository.
