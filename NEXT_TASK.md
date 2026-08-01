# Next task

## Current compact product handoff

Quick Setup is the primary offline workflow: choose a physical keyboard,
capture a key, describe one supported safe action, review it, save it, and
optionally turn on complete key override for the current Agent session.

Protocol v12 and ADR 0225 add the opt-in override without a Driver or elevation.
It suppresses matching assigned scan codes globally on every keyboard, is off
after restart, leaves F12 and injected input untouched, and fails open if the
Windows hook is unavailable.

## Accepted manual verification

The following real-hardware check passed on 2026-08-01 with a harmless built-in
Notepad launch binding on physical Numpad 1:

1. Focus any text field and confirm the assigned key normally types there while
   complete key override is off.
2. Turn complete key override on and press the assigned key once.
3. Confirm Notepad opens once and the key character does not reach the focused
   text field.
4. Confirm the same key on another keyboard is also suppressed, because this is
   global-by-key rather than per-device.
5. Turn the option off and confirm normal typing immediately returns.

Notepad opened once and the focused Quick Setup field remained empty. The
override was turned off immediately after verification. The suppressed
transition enters a dedicated bounded callback queue because Windows does not
redeliver it through Raw Input; do not add timing correlation or a Driver.

The compact deliverable is complete. The current Persian guide is included in
the portable directory, the ZIP is recreated by the publish script, and an
isolated launch verified that the packaged App starts its colocated Agent.
Media Library and playlists remain available for user-imported files; no
unlicensed media is bundled.

There is no required implementation task left in the accepted local scope.
Future work should start only from a concrete user-visible defect or a separate
explicit product increment.
