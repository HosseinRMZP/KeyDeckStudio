# Phase 1 manual acceptance test

## Purpose

This procedure proves the behavior that automated tests cannot: Windows Raw Input exposes two physical keyboards separately and only Numpad 1 on the selected device launches Notepad. It also verifies persistence, operational state, the emergency toggle, repeat suppression, diagnostics, sleep/resume resilience, basic keyboard focus, and the deliberate non-exclusive limitation.

Do not report full Phase 1 acceptance without completing this test in an interactive Windows 11 x64 session. No step requires Administrator rights, creates or installs a Driver, installs a certificate, or writes outside the repository when the data override below is used.

## Preconditions

- Windows 11 x64 and the SDK selected by `global.json`.
- Two keyboard-class devices physically connected; for example, a laptop/internal keyboard plus a USB numpad, or two USB keyboards.
- A physical Numpad 1 key on the device to dedicate.
- No Remote Desktop, VM keyboard integration, KVM/remapping utility, or vendor macro layer that intentionally merges devices, unless that limitation is what is being investigated.
- The App and Agent are stopped before selecting the verification data root.

Windows can expose composite or identical devices in surprising ways. Record the make/model and connection topology in the result, but do not copy full interface paths or serial numbers into an issue.

## 1. Build with isolated data

Open PowerShell in the repository root:

```powershell
$verificationDataRoot = Join-Path (Get-Location) '.artifacts\manual-data'
New-Item -ItemType Directory -Force -Path $verificationDataRoot | Out-Null
$env:KEYDECKSTUDIO_DATA_ROOT = $verificationDataRoot

.\tools\scripts\Build.ps1
.\tools\scripts\Test.ps1
```

Expected: all commands exit successfully. If verification needs a completely new store, choose a new child name such as `.artifacts\manual-data-run2`; do not delete or repoint the production LocalAppData directory.

## 2. Start Agent and App

Start the App through the repository script. It inherits the repo-local data root and starts or connects to exactly one per-user Agent:

```powershell
.\tools\scripts\Run-Phase1.ps1
```

Expected: exactly one per-user Agent is active, the App connects, the tray state is visibly Enabled, and neither process prompts for elevation.

## 3. Prove device separation

1. Open Devices/Diagnostics and confirm at least two connected keyboard entries are visible.
2. Select the intended external keyboard or numpad from the device list.
3. Press a harmless key on the other keyboard, then on the selected keyboard, and watch the transient last-device field.

Expected: the entries/last-device identity alternate consistently. A reconnect may change the runtime handle, but only an exactly reproduced fingerprint is accepted. A device with a reliable hardware serial should survive an interface-path/port change; a path-fallback device may require re-selection after a USB-port move.

If only one logical keyboard is shown, stop this acceptance test and record `Hardware acceptance blocked: Windows or intermediary merged devices`. That is a real limitation, not a passing result. Try a direct USB port and disable only user-controlled remapping software; do not install a Driver.

## 4. Capture and save the binding

1. Select the intended numpad as the binding device.
2. Enter Listen/Capture mode and physically press Numpad 1 on that device once.
3. Confirm the preview identifies the selected device and a physical numpad key, with nonzero scan code, virtual key, and extended flag shown explicitly.
4. Use **Save Notepad binding**. Phase 1 fixes this action to the allowlisted system Notepad executable with an empty argument list and repeat disabled.

Expected: capture mode does not execute Notepad. Saving succeeds and the binding appears enabled. Main-row `1` must not silently become the Numpad 1 binding.

## 5. Selected-device and repeat behavior

1. Close existing Notepad windows so launches are easy to count.
2. Tap Numpad 1 once on the selected numpad.
3. Close the launched Notepad, then hold Numpad 1 long enough to generate keyboard repeat.
4. Close Notepad again, then press the equivalent Numpad 1/key on the non-selected keyboard several times.

Expected:

- one selected-device tap produces one real Notepad launch;
- one held press produces no more than one launch until release;
- input from the other device produces zero binding executions;
- diagnostics/errors remain responsive and the Agent stays alive.

This is `NonExclusivePerDevice`: the key is still delivered normally to the foreground application. To observe that limitation safely, focus an ordinary text field with no shortcut meaning and press the selected key; its normal input may appear in addition to the KeyDeck action. This is expected and must not be reported as per-device suppression.

## 6. Disabled and emergency toggle

1. Disable KeyDeck Studio from the Dashboard or tray and verify the text/icon state says Disabled.
2. Tap and hold the selected Numpad 1. Release it.
3. Press `Ctrl+Alt+Shift+F12` once on either keyboard, then release every chord key.
4. Verify state is Enabled and tap selected Numpad 1 once.
5. Hold the emergency chord long enough for repeat, then release it.

Expected:

- while Disabled, no profile action executes; device maintenance and emergency recognition continue;
- one non-repeat F12 key-down changes Disabled to Enabled, and another F12 press after F12 has been released changes Enabled to Disabled;
- repeat key-downs while F12 is held do not oscillate state;
- a chord from any keyboard works and is not consumed from the foreground application in Phase 1;
- after re-enabling, one selected-device press again launches exactly one Notepad.

If a Paused control is exposed, the emergency chord changes Paused to Disabled, not directly to Enabled.

## 7. Restart persistence

1. Return to Enabled, then close the App and exit the Agent through their normal controls.
2. Restart with the same `KEYDECKSTUDIO_DATA_ROOT` value.
3. Verify the same connected device is selected automatically and its persisted Numpad 1 binding appears.
4. Tap selected Numpad 1, then the equivalent key on the other keyboard.

Expected: selected input still launches once; other-device input does not. If the selected device was unplugged during restart, the saved selection and binding remain stored but must fail closed until that exact device is resolved, rather than attach to an arbitrary keyboard.

## 8. Diagnostics and privacy check

Verify the diagnostics view shows Agent/IPC status, operational state, connected and selected device, last trigger-relevant normalized key metadata, last action result, and recent errors. Disconnect/reconnect the test device and confirm the UI updates without a crash.

Inspect the repository-local verification directory/logs. They may contain binding/device metadata and redacted errors; they must not contain plaintext typed sentences, an append-only raw key stream, secrets, or complete device-interface paths. Release-style logging must not emit one Trace record per observed key by default.

## 9. Sleep/resume and keyboard-focus check

1. With the Agent Enabled and the selected keyboard connected, put Windows to sleep using the normal system UI; do not use an elevated script.
2. Resume, wait for the interactive desktop, refresh the App, and verify the Agent remains connected, input registration returns `Registered`, and the keyboard list is populated.
3. Tap selected Numpad 1 once and then the equivalent key on the other keyboard.
4. Use only `Tab`, `Shift+Tab`, `Space`, and arrow keys to visit the mode buttons, device selector, capture controls, binding controls, refresh, and language button.

Expected: the Agent does not crash across resume; the selected binding still filters by the exact fingerprint and launches once when that fingerprint is resolved. Every reachable button has a visible accent focus border, state is expressed in text rather than color alone, and the dark text/background contrast remains readable. Record Fail or Blocked rather than assuming success if the hardware/firmware does not reproduce the same fingerprint after resume.

## Evidence record

Record Pass/Fail/Blocked plus short evidence for each row:

| Check | Result | Evidence |
|---|---|---|
| build and automated tests | Pass | Release build: 0 errors; 212/212 tests passed |
| App/Agent unelevated startup | Pass | both processes connected without an elevation prompt |
| two distinct devices | Pass | external keyboard and internal laptop keyboard remained separate |
| capture does not execute | Pass | capture stored the physical key without running the action |
| selected device launches once | Pass | one post-restart external-key press ran one saved action |
| other device does not launch | Pass | three equivalent laptop-key presses ran zero actions |
| hold/repeat launches at most once | Pass | a three-second hold produced one completed action |
| Disabled suppresses actions | Pass | saved action did not run while Disabled |
| emergency edge toggle | Pass | Enabled/Disabled and Paused/Disabled edges changed once without repeat oscillation |
| persistence after restart | Pass | selected external device and binding restored and routed correctly |
| diagnostics/redaction | Pass | diagnostics remained responsive and repository-local logs passed redaction inspection |
| sleep/resume recovery | Pass | App/Agent recovered and input registration returned |
| keyboard-only focus/contrast | Pass | 100% DPI UI Automation focus and contrast checks passed |
| no Driver/certificate/admin prompt | Pass | none created, installed, or requested |

## Known limitations

- This test cannot make indistinguishable devices stable if Windows provides no serial/port-stable identity.
- Raw Input identifies origin but does not block foreground delivery.
- The emergency chord depends on the user-session Agent being responsive; it is not a kernel recovery mechanism.
- RDP/VM/KVM/remapper stacks may expose a single virtual device and invalidate the two-device premise.
- Phase 2+ actions, OBS, overlays, AI, packs, Community, hooks, and Driver modes are outside this acceptance test.
