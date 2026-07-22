# Next task

## Objective

Run the final packaged Phase 1 end-to-end regression and portable-launch smoke;
add no new product feature.

## First scope

- Publish the existing portable x64 App and Agent under `.artifacts` using the
  repository script and an isolated repository-local data root.
- Verify the packaged App starts, reaches its colocated Agent, opens Dashboard,
  Keyboard Designer, and AI Action Lab without crashing, and exits cleanly.
- Verify the smoke does not execute a binding, alter physical device state, or
  write outside the repository.
- Fix only a confirmed packaging, launch, or navigation regression; avoid
  refactoring and visual redesign.

## Acceptance criteria

- Portable publish succeeds and the packaged App/Agent launch and close cleanly.
- Release Build and all current automated tests remain successful.
- No Phase 2+, Community runtime, Driver, elevation or system change is added.

## Explicitly out of scope

- New actions, UI redesign, physical hardware automation, and Phase D.
- Driver, certificate, privileged helper or files outside the repository.
