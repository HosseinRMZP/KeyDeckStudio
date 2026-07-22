# Next task

## Objective

Return to Phase 1 and perform a focused screen-reader semantics audit of
Keyboard Designer; add no new product feature.

## First scope

- Inspect current UI Automation names, help text, control types, and status
  reporting before editing.
- Verify icon-only or context-dependent controls expose meaningful accessible
  names without leaking device paths or typed text.
- Verify important connection, capture, and binding status changes are exposed
  appropriately to assistive technology.
- Fix only confirmed semantic defects while preserving commands, bindings,
  keyboard navigation, and the current visual theme.

## Acceptance criteria

- Interactive Keyboard Designer controls expose meaningful non-sensitive
  accessible names, and important status regions have appropriate semantics.
- No Phase 2+, Community runtime, Driver, elevation or system change is added.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Visual redesign, new actions, localization rewrite, navigation/layout changes,
  and Phase D.
- Driver, certificate, privileged helper or files outside the repository.
