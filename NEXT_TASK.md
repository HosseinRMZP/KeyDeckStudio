# Next task

## Objective

Complete the remaining Phase 1 Persian/English localization cleanup. Do not add
profiles, plugins, network AI, exclusive input, or any Phase 2+ behavior.

## First scope

- Replace hard-coded Dashboard, diagnostics, capture, and status strings with
  resource-backed Persian/English text.
- Preserve technical identifiers in left-to-right runs so Persian sentence
  order remains readable.
- Keep the current graphite/violet UI and all behavior unchanged.

## Procedure

1. Inventory hard-coded user-visible strings in App XAML and `MainViewModel`.
2. Add only the missing English/Persian resource keys and bind them safely.
3. Verify Persian direction with embedded technical values.
4. Run the UI smoke checks, Release Build, and full tests.

## Acceptance criteria

- No functional regression in device selection, capture, or bindings.
- Persian and English status text is readable and no technical token reorders.
- Keyboard focus, layout, and contrast checks still pass.
- No new feature, Driver, elevation, system installation, or external write.

## Explicitly out of scope

- Exclusive foreground-key suppression.
- Driver or HID filter work.
- Visual redesign, plugins, network AI, profiles/layers, or another large
  feature.
