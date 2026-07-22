# Next task

## Objective

Return to Phase 1 and perform a low-risk responsive-layout audit of Keyboard
Designer at common laptop and desktop window sizes; add no new product feature.

## First scope

- Inspect the current XAML and existing UI Automation coverage before editing.
- Verify 1366x768 and 1920x1080 layouts for clipped controls, nested scrollbars,
  unusable panels and minimum-size behavior.
- Fix only confirmed layout defects while preserving the current gaming theme,
  commands, bindings and accessibility names.
- Add or update focused UI/layout tests where deterministic.

## Acceptance criteria

- Keyboard canvas, device list and binding editor remain reachable at both
  target sizes without a crash.
- No Phase 2+, Community runtime, Driver, elevation or system change is added.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Visual redesign, new actions, localization rewrite and Phase D.
- Driver, certificate, privileged helper or files outside the repository.
