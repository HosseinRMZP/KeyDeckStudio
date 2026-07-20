# Next task

## Objective

Perform a focused Phase 1 release-readiness audit. Do not add an installer,
profiles, plugins, network AI, exclusive input, or any Phase 2+ behavior.

## First scope

- Verify the documented clean Restore, Release Build, Test, and repo-local Run
  workflow from the existing scripts.
- Check that generated data and release artifacts stay under the repository and
  remain excluded from Git.
- Correct only concrete documentation or packaging-script defects found by the
  audit; keep runtime behavior unchanged.

## Procedure

1. Compare `README.md`, `PROGRESS.md`, and launch scripts with the current x64
   output paths and data-root behavior.
2. Run the documented workflow in a repository-local verification directory.
3. Fix only reproducible handoff defects and add focused tests when behavior
   changes.
4. Record the exact commands and results.

## Acceptance criteria

- A new developer can Restore, Build, Test, and launch from the documented
  commands without elevation.
- No generated database, log, profile, or release output is tracked by Git.
- Existing Phase 1 behavior and all automated tests remain unchanged.
- No new feature, Driver, elevation, system installation, or external write.

## Explicitly out of scope

- Exclusive foreground-key suppression.
- Driver or HID filter work.
- Visual redesign, plugins, network AI, profiles/layers, or another large
  feature.
