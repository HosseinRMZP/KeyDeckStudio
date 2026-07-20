# Product specification

## Status and product promise

KeyDeck Studio is a Windows 11 x64 desktop application that maps keyboard-device events to user-approved actions. This revision defines the full product direction but implements only **Phase 0 and the Phase 1 vertical slice**. Anything described as future is not available and must not be presented as working.

The long-term product is broader than keyboard customization: it combines a
Visual Keyboard Automation Tool, Streamer Media Library, user-generated content
platform, Soundboard Marketplace, Video Meme Library, Camera Effects Library,
and Creator Social Network. The future platform is specified in
`COMMUNITY_PLATFORM.md`; this statement changes the roadmap, not current runtime
scope.

The intended final desktop presentation is recorded in `UI_VISUAL_DIRECTION.md`. That visual target
does not enable or accelerate any later-phase capability by itself.

The core promise for Phase 1 is: a user can dedicate Numpad 1 on one selected physical keyboard to launching Notepad, without the same key on another keyboard invoking that binding, and the binding survives restart.

## Users and primary jobs

- A streamer wants a spare numpad to behave like a small software Stream Deck.
- A gamer wants application-specific controls without running the desktop application as Administrator.
- A creator wants predictable bindings that remain safe when devices disconnect or profiles are malformed.
- A privacy-conscious user wants local-first behavior without keylogging or default telemetry.

## Phase 1 functional scope

### Device discovery and selection

The Agent registers for Raw Input and device-change notifications, displays connected keyboard-class devices, and persists the selected device fingerprint. Each connection has a runtime handle plus a best-effort fingerprint derived from VID/PID and either an available hardware serial or a normalized interface-path fallback. Runtime handles are never persisted as identity. A serial-backed fingerprint survives an interface-path change; a path-backed fingerprint may not survive a USB-port move.

Phase 1 verifies the selected source during key capture and permits a local nickname and
validated visual-layout assignment for each stable device identity. It does not yet provide
a dedicated multi-key pairing/ambiguity-warning workflow. Identical devices without a usable
serial can therefore become ambiguous after a USB-port change; that workflow is explicitly deferred.

### Input behavior

Phase 1 saves one exact Numpad 1 `KeyDown` trigger and ignores repeat keydown messages. Scan code, virtual key, and the extended-key flag distinguish numpad keys from visually similar main-keyboard/navigation keys. General `Press`, `KeyUp`, `Hold`, debounce, cooldown, and configurable trigger kinds remain later-phase work.

The only implemented input mode is `NonExclusivePerDevice`. It filters KeyDeck Studio bindings by source device; it does not prevent Windows or the foreground application from receiving the key. A separate numpad, or hardware capable of emitting F13-F24, gives the least intrusive experience.

### Binding and action

The user can listen for Numpad 1, review the sending device and normalized key data, and save one local binding to the constrained Launch Application action for Notepad. Saving and executing are separate operations. The launcher accepts only `notepad.exe`, resolves it to the absolute Windows system path, rejects arguments, and does not invoke a shell.

Phase 1 processes input sequentially and records the latest typed action result for diagnostics. Configurable execution policies, process-lifetime cancellation, and action timeouts remain Phase 2 work.

### Operational state and emergency chord

The Agent has three domain states:

- `Enabled`: normal trigger evaluation and action execution;
- `Paused`: no profile action execution, intended as a temporary user-visible suspension;
- `Disabled`: no binding action execution; device maintenance, an already-requested foreground capture, and emergency-shortcut recognition continue.

Phase 1 exposes all three states in both the Dashboard and tray menu.

The fixed shortcut `Ctrl+Alt+Shift+F12` is device-independent. The first non-repeat F12 key-down with exactly Ctrl, Alt, and Shift changes Enabled or Paused to Disabled; from Disabled it changes to Enabled. Windows repeat key-downs while F12 is held do not toggle again. It is fixed and non-configurable in Phase 1, remains recognized while Disabled, and is observed rather than consumed. Any future replacement workflow must prove a replacement is registered before removing this default.

### Persistence and diagnostics

The selected device fingerprint and exact Notepad binding are stored locally. Device aliases and operational-mode persistence are not implemented in Phase 1. Production resolves its data root to `%LOCALAPPDATA%\KeyDeckStudio`; tests and manual verification set `KEYDECKSTUDIO_DATA_ROOT` to a repository-local `.artifacts` directory.

Diagnostics show at least Agent/connection status, discovered and selected device, last normalized trigger-relevant event, current operational state, last action result, and recent redacted errors. Diagnostics are not a keystroke history.

## Phase 1 acceptance criteria

Phase 1 is accepted only when all of the following are evidenced:

1. Restore, build, and automated tests succeed on the pinned .NET SDK.
2. App and per-user Agent run and communicate without elevation.
3. Two connected keyboards are shown as distinct when Windows exposes them distinctly.
4. Numpad 1 from the selected keyboard opens a real Notepad process once per physical press.
5. The equivalent key from the other keyboard does not execute the binding.
6. A held key does not repeatedly launch Notepad.
7. Disabled suppresses actions, and the emergency chord restores Enabled.
8. Restarting both processes preserves the binding and selection when the device can be matched.
9. Diagnostics identify the most recent device/key and actionable errors without secrets or typed text.
10. No Driver or certificate is generated or installed, and no normal action requires Administrator rights.

The hardware-dependent items require the procedure in `MANUAL_TEST_PHASE1.md`; automated tests alone cannot prove them.

## Quality attributes

- Input callbacks enqueue and return; they do no I/O or process launching.
- The Agent input and action queues are independently bounded. Overflow is non-blocking and exposed through aggregate dropped-event/action counters.
- Raw Input interfaces sharing a Windows physical-device container are shown as one keyboard; unresolved interfaces remain separate to avoid merging equal models.
- Actions execute sequentially away from input evaluation. Paused or Disabled cancels active work and invalidates pending actions.
- Near-zero idle CPU and sub-50-ms local scheduling remain performance targets; no benchmark result is claimed.
- Device arrival/removal is handled with fail-closed runtime-handle replacement. Sleep/resume robustness is included in the manual procedure and is not claimed as automated evidence.
- The UI uses native keyboard-focusable controls, an explicit button-focus border, text state labels, and dark contrast resources. Keyboard-only/contrast acceptance remains a manual check.
- English and Persian resource separation, RTL layout, and readable shortcut notation are architectural requirements, although complete localization is beyond Phase 1.

## Explicit non-goals for this revision

No OBS, overlay/media engine, online or deterministic AI builder, Community backend, pack importer, arbitrary webhook, PowerShell/shell action, global hook-based blocking, updater, installer, code signing, or per-device filter Driver is delivered in Phase 0/1.

## Future profile and Community contract

`AutomationProfile` means local devices, physical keys, bindings, layers and
actions. `CreatorProfile` means account/social identity, content and public
collections. New contracts must never use ambiguous `Profile` or sync local
executable paths, secrets, device handles or absolute file paths.

Guest Mode keeps local automation available without an account. Sign-in becomes
mandatory only for uploads, Likes/Follows, public identity/collections, cloud
backup and cross-device sync. Community screens and routes remain absent while
their flags are off. See `AUTHENTICATION.md`, `MEDIA_PIPELINE.md`,
`CAMERA_EFFECTS.md`, `MODERATION_AND_COPYRIGHT.md`, and `CLOUD_SYNC.md`.

## Current development-build additions

After the original Phase 1 acceptance work, the local development build gained reviewed
handlers for a user-selected application, a bounded local audio file, and explicit
single-line text. It also includes a deterministic offline Persian/English intent parser
for the four supported action categories. The parser creates inert typed proposals only;
it does not generate code, execute a prompt, call a network model, or bypass the file
pickers and Agent-side validation. These additions do not imply completion of the general
action graph or AI-provider phases.
