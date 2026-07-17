# ADR 0004: Exclusive input modes are explicit and deferred

- Status: Accepted
- Date: 2026-07-17

## Context

Users may expect a dedicated numpad key not to affect the foreground application. Windows Raw Input identifies a source device but does not consume its event. A low-level hook can suppress a key globally but lacks reliable device identity. True per-device suppression requires a signed kernel/HID filter Driver with Administrator installation and a substantial recovery/security burden.

## Decision

Model three distinct modes and never blur their guarantees:

1. `NonExclusivePerDevice` — Phase 1 default and only enabled mode. Raw Input attributes the keyboard and filters KeyDeck Studio bindings. The key still reaches the foreground application.
2. `GlobalExclusiveByKey` — future opt-in user-session mode using `WH_KEYBOARD_LL`. A selected key is blocked on **all** keyboards, never claimed as device-specific. Self-injected events are ignored. It requires a clear warning and fail-open behavior.
3. `PerDeviceExclusiveDriver` — future research requiring a KMDF HID filter, signing, Administrator install/uninstall, recovery, and explicit user authorization. It is not built, installed, or prototyped in Phase 0/1.

Do not correlate Raw Input and hook timestamps as a purportedly reliable per-device block. Recommend a separate numpad or hardware emitting F13-F24 for the least disruptive Phase 1 experience.

The fixed Phase 1 emergency shortcut is `Ctrl+Alt+Shift+F12`. A non-repeat F12 key-down from any keyboard changes Enabled/Paused to Disabled or Disabled to Enabled. F12 repeat key-downs are ignored until F12 is released; Phase 1 does not require every modifier to be released before a later F12 press. The shortcut remains recognized while Disabled, is non-configurable, and is observed rather than consumed. A future configurable replacement cannot remove this default until the replacement is successfully registered.

## Consequences

- Phase 1 is safe, unelevated, and device-aware, but cannot promise exclusive behavior.
- UI and documentation must show the active mode and its exact scope.
- Future global blocking cannot dedicate the same key on only one keyboard.
- Driver work is a separate optional phase with explicit approval and cannot be smuggled into ordinary build/test/install flows.
