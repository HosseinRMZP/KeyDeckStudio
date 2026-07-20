# ADR 0002: Raw Input for keyboard-device attribution

- Status: Accepted
- Date: 2026-07-17

## Context

Ordinary WPF key events and low-level keyboard hooks do not reliably identify the originating physical keyboard. Phase 1 must distinguish a selected USB keyboard/numpad from another keyboard without elevation or a Driver.

## Decision

Use Windows Raw Input through explicit P/Invoke:

- enumerate with `GetRawInputDeviceList` and `GetRawInputDeviceInfo`;
- register keyboard input with `RegisterRawInputDevices`, `RIDEV_INPUTSINK`, and `RIDEV_DEVNOTIFY`;
- receive `WM_INPUT` and `WM_INPUT_DEVICE_CHANGE` on a dedicated hidden/message window;
- parse with `GetRawInputData` into a platform-neutral `NormalizedKeyEvent`;
- preserve scan code, virtual key, extended flag, direction, repeat state, modifiers, and device handle long enough to resolve identity;
- copy/normalize, perform a non-blocking bounded enqueue, and return from the callback.

Persist a versioned fingerprint from VID/PID plus a reliable hardware serial when one is exposed; otherwise use the normalized interface path as a best-effort fallback. Never use the runtime handle as durable identity. Hash/redact sensitive path material in diagnostics. Phase 1 selects from the enumerated list, verifies the capture source, and may attach a cosmetic local nickname to the stable identity. Multi-key pairing and an explicit ambiguity warning for serial-less devices remain deferred Device Manager enhancements.

Recorded synthetic Raw Input vectors exercise the parser without hardware. Real source attribution remains a separate manual test.

## Consequences

- Phase 1 can filter its own binding by source keyboard without a Driver or Administrator rights.
- Raw Input does not suppress the key; the foreground application still receives it.
- Device handles change across reconnect, and stable matching is not guaranteed for identical serial-less hardware.
- Message callbacks must remain exceptionally small; all I/O and execution occurs downstream.
- A low-level hook is not used to infer per-device identity, and timing correlation between hook and Raw Input events is explicitly rejected as a reliable solution.
