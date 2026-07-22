# Next task

## Objective

Return to Phase 1 and perform a focused foreground-request/background-poll
ordering audit; add no new product feature.

## First scope

- Verify an older background `GetSnapshot` response cannot overwrite a newer
  foreground mode, capture, binding, device-setting, scan, or selection result.
- Keep polling bounded to one in-flight request and suppress or discard stale
  poll responses while a foreground Agent request owns the UI handshake.
- Verify failure, disconnect, and reconnect clear transient ownership without
  replaying a foreground request or stopping future polling.
- Fix only confirmed request-ordering defects; do not execute bindings or
  change physical device state during automated verification.

## Acceptance criteria

- Foreground responses remain authoritative over older polls, requests stay
  bounded, and reconnect resumes polling without replay.
- No Phase 2+, Community runtime, Driver, elevation or system change is added.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Visual redesign, new actions, physical unplug/replug automation,
  navigation/layout changes, and Phase D.
- Driver, certificate, privileged helper or files outside the repository.
