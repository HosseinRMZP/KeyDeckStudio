# Next task

## Objective

Return to Phase 1 and perform a focused Persian/English localization parity and
mixed-direction audit of Keyboard Designer; add no new product feature.

## First scope

- Verify the English and Persian resource dictionaries contain the same keys.
- Inspect user-visible Designer strings for hard-coded text that should be
  localized, while keeping technical identifiers readable and the physical
  keyboard canvas left-to-right.
- Verify switching language updates accessible names and status labels without
  stale English/Persian text.
- Fix only confirmed localization defects while preserving commands, bindings,
  keyboard navigation, and the current visual theme.

## Acceptance criteria

- Resource keys remain in parity and the Designer's localized labels and
  accessible names update correctly in both directions.
- No Phase 2+, Community runtime, Driver, elevation or system change is added.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Visual redesign, new actions, broad translation rewrite, navigation/layout
  changes, and Phase D.
- Driver, certificate, privileged helper or files outside the repository.
