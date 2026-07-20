# Next task

## Objective

Complete and record the canonical post-restart, two-keyboard Phase 1 hardware
acceptance check. Do not start Phase 2 or another feature before this evidence
is captured.

## Preconditions

- External keyboard `VID_2516 PID_017F` is connected.
- The saved Numpad 1 physical key (`scan 0x4F`) binding opens Notepad.
- The Release build is current.
- `KEYDECKSTUDIO_DATA_ROOT` remains inside the repository under `.artifacts/`.

## Procedure

1. From the repository root, run:

   ```powershell
   .\tools\scripts\Run-Phase1.ps1
   ```

2. Confirm that the external device and saved binding were restored after the
   App/Agent restart.
3. Press the mapped external key once. Confirm exactly one completed Notepad
   action, with no repeat burst.
4. Close Notepad.
5. Press the equivalent laptop key three times. Confirm that KeyDeck runs zero
   Notepad actions.
6. Record the anonymized device/action evidence and result in:
   - `docs/PHASE1_VERIFICATION_STATUS.md`
   - `docs/MANUAL_TEST_PHASE1.md`
7. If the check passes, rerun the Release Build and the full test suite before
   declaring Phase 1 accepted. If it fails, make only the smallest focused fix
   to device identity/restore behavior and add a regression test.

## Acceptance criteria

- One external-key press produces exactly one bound action.
- Three equivalent laptop-key presses produce zero bound actions.
- The result remains correct after an App/Agent restart.
- No raw typed text or full stable device identifier is written to logs/docs.
- No Driver, certificate, elevation, system installation, or file outside the
  repository is used.

## Explicitly out of scope

- Exclusive foreground-key suppression.
- Driver or HID filter work.
- Visual redesign, plugins, network AI, profiles/layers, or another large
  feature.
