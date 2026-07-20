# Visual keyboard manual acceptance

Run this only in an interactive Windows 11 x64 session. Set `KEYDECKSTUDIO_DATA_ROOT` to an absolute directory below `.artifacts` before launching so verification does not modify the production profile. No step requires elevation, a Driver, a certificate, or a keyboard hook.

## Numpad checkpoint

1. Connect two keyboard-class devices and open **Keyboard Designer**.
2. Scan devices, select the standalone numpad, assign **Standalone Numpad**, and optionally save a nickname.
3. Press and release every one of its 17 keys with Num Lock on and off.
4. Verify only the selected device lights the visual keys, key-up clears the light, holding a key does not flicker, and main-row `1`/main Enter do not light Numpad `1`/Enter.
   Turn **Live input monitoring** off and verify highlights and new unmapped entries stop while
   saved bindings, Identify, Capture, and the emergency shortcut remain operational. Re-enable
   it and verify highlighting resumes without replaying keys pressed while monitoring was off.
5. Click a key, save the fixed Notepad KeyDown binding, and verify one tap launches once while hold/repeat and the other device do not launch again.
   Verify the keycap shows a short action label without exposing full paths or inserted text.
   A sequence shows its step count, and a fully disabled assignment shows an `OFF` badge.
6. Start capture: verify the first valid selected-device key opens the editor, other-device and repeat events are ignored, Escape cancels, and an untouched capture expires after 15 seconds.
7. Restart App/Agent using the same repository-local data root and verify nickname, layout, selection, and binding survive.

## Full-size checkpoint

1. Select a 104-key ANSI keyboard and assign **Full Size ANSI (104-key)**.
2. Verify all blocks are present: function row, alphanumeric block, navigation/arrows, modifiers, and the 17-key numpad.
3. Spot-check main/numpad Enter, number-row/numpad `1`, arrows/numpad navigation, Print Screen, Pause, left/right Ctrl and Alt, wide Backspace/Enter/Shift/Space/zero, and tall numpad Add/Enter.
4. Exercise zoom, Fit, horizontal/vertical scrolling, Persian/English switching, keyboard-only focus, and Windows display scaling. The physical canvas must remain left-to-right under Persian UI.
5. Press a key not represented by the assigned template and verify a bounded physical-metadata entry appears under Unmapped input without typed text.

## TKL checkpoint

1. Select a tenkeyless keyboard and assign **TKL ANSI (87-key)**.
2. Verify the function row, ANSI alphanumeric block, system cluster, six-key navigation block,
   and arrows are present, with no numpad block.
3. Spot-check main Enter, number-row `1`, Print Screen, Pause, Insert/Delete, arrows, and
   left/right Ctrl and Alt against the selected physical device.
4. Press a numpad key on another device and verify it neither lights a TKL key nor creates a
   binding for the selected TKL device.

## Generic-keyboard checkpoint

1. Select **Generic Keyboard (101-key)** for a classic ANSI keyboard without Windows/Menu
   keys.
2. Verify the full-size blocks and 17-key numpad are present, while the bottom row contains
   Ctrl, Alt, a wide Space key, Alt, and Ctrl without Windows/Menu keys.
3. Spot-check main/numpad `1`, main/numpad Enter, arrows, and modifiers. Inputs not represented
   by this fallback template must appear only as bounded unmapped metadata.

Record hardware model/topology anonymously and mark any merged-device, firmware, ISO/JIS, RDP, VM, KVM, or vendor-remapper mismatch as Blocked rather than Passed.
