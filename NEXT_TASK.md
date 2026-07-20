# Next task

## Objective

Perform one bounded final Phase 1 visual-consistency pass at common desktop
sizes. Do not change input, binding, action, persistence, or Agent behavior.

## First scope

- Check Dashboard, Keyboard Designer, and Smart Action Lab at 1366x768 and
  1920x1080 in English and Persian.
- Fix only clipping, overflow, inconsistent spacing, and unreadable state
  colors that are visible in those checks.
- Keep the current graphite/violet design and all controls functional.

## Procedure

1. Capture repository-local screenshots at both target sizes and languages.
2. Record concrete visual defects before editing.
3. Apply the smallest XAML/resource-only corrections.
4. Run UI smoke checks, Release Build, and all tests.

## Acceptance criteria

- No clipped primary controls or unusable scroll regions at either target size.
- Persian text remains readable with technical values kept left-to-right.
- Keyboard navigation and contrast smoke checks pass, and all 206 tests pass.
- No new feature, Driver, elevation, system installation, or external write.

## Explicitly out of scope

- Exclusive foreground-key suppression.
- Driver or HID filter work.
- Visual redesign, plugins, network AI, profiles/layers, or another large
  feature.
