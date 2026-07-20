# Next task

## Objective

Perform a small, Phase 1-only UI polish pass against the supplied visual
references. Do not add profiles, plugins, network AI, exclusive input, or any
other Phase 2+ behavior.

## First scope

- Improve spacing, typography hierarchy, and empty/error-state clarity in the
  existing Dashboard and Keyboard Designer.
- Preserve the current graphite/violet theme and all working controls.
- Make only focused XAML/resource changes and add/update UI smoke assertions
  where behavior or accessibility changes.

## Procedure

1. Capture the current Dashboard and Designer at 100% DPI.
2. Compare only alignment, spacing, typography, focus visibility, and empty
   states with the supplied references.
3. Apply the smallest coherent XAML/resource patch.
4. Run the UI smoke checks, Release Build, and full tests.

## Acceptance criteria

- No functional regression in device selection, capture, or bindings.
- Layout remains usable at 1560x940 and 100% DPI.
- Keyboard focus and contrast checks still pass.
- No new feature, Driver, elevation, system installation, or external write.

## Explicitly out of scope

- Exclusive foreground-key suppression.
- Driver or HID filter work.
- Visual redesign, plugins, network AI, profiles/layers, or another large
  feature.
