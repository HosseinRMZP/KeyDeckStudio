# Next task

## Objective

Add a repository-local, framework-dependent Phase 1 portable bundle workflow.
Do not add an installer, updater, Driver, elevation, or any Phase 2+ behavior.

## First scope

- Add one PowerShell publish script that writes only below
  `.artifacts/publish/phase1-x64`.
- Publish the existing x64 App and its Agent dependency without changing
  runtime behavior or requiring Administrator access.
- Document how to create and launch the portable output.

## Procedure

1. Inspect current MSBuild output properties and Agent launch resolution.
2. Add the smallest deterministic publish script and keep all output ignored.
3. Launch the published App with a repository-local data root and confirm its
   Agent connects.
4. Run Release Build and all tests, then document exact results.

## Acceptance criteria

- The script exits successfully and produces a runnable x64 bundle only under
  `.artifacts`.
- The published App starts its matching Agent and uses repository-local data.
- No generated output is tracked, and all 205 tests still pass.
- No new feature, Driver, elevation, system installation, or external write.

## Explicitly out of scope

- Exclusive foreground-key suppression.
- Driver or HID filter work.
- Visual redesign, plugins, network AI, profiles/layers, or another large
  feature.
