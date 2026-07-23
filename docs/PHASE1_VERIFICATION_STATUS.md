# Phase 1 verification status — 2026-07-23

This evidence ledger records full Phase 1 acceptance on the user's Windows 11 x64 hardware.
The automated suite and the interactive exit gate in `MANUAL_TEST_PHASE1.md` both pass.

## Automated evidence

- Release build succeeds with zero compiler/analyzer warnings and zero errors.
- All 689 automated tests pass on Windows x64.
- The process integration suite starts the real App and Agent in isolated instances, opens
  Keyboard Designer through the App smoke path, verifies same-user IPC, and cleans up its processes.
- A process-level restart test starts the Agent twice against one repository-local SQLite store.
  It restores a disconnected selected-device identity and its binding without attaching that
  binding to any connected device.
- A lifecycle test stops and restarts the Agent while the App remains open. The App observes both
  loss and recovery, reconnects through a new pipe connection, and remains alive throughout.
- Device-handle tests prove immediate fail-closed removal, safe handle reuse, stale-enumeration
  rejection, and grouped-interface routing. Runtime-state tests clear pressed-key visualization
  when a device disappears.
- Isolated Agent logging tests retain operational events while rejecting routine host-lifetime
  messages that disclose the content-root path. Secret-bearing values remain redacted.
- A WPF accessibility/layout smoke test opens Keyboard Designer at the minimum supported window
  size, verifies native tab stops and the explicit focus border, checks theme contrast ratios, and
  proves the physical canvas remains left-to-right under a right-to-left window.
- The same process smoke path verifies the top toolbar, device list, keyboard canvas, binding
  editor, and status bar remain contained and reachable at 1366x768 and 1920x1080 in both
  left-to-right and right-to-left window directions. No layout defect was confirmed, so the
  existing panel dimensions and visual theme were left unchanged.
- The initialized Designer is also traversed by keyboard at 1366x768. The smoke check reaches the
  device panel, physical keycaps, and binding editor, verifies focused off-screen keycaps and the
  trigger picker scroll into view, and confirms save/delete controls remain configured as tab
  stops. The previously unreachable empty device list is now an explicit tab stop.
- Screen-reader semantics now provide localized names for layout, zoom, device, action, delay,
  trigger, and the icon-only sequence removal control. Agent connection, identification, capture,
  sequence, selected binding, and Designer summary statuses are polite live regions. Physical
  keycaps expose only their key label as their automation name; action text and device paths are
  not copied into that name.
- English and Persian resource dictionaries are verified to contain identical key sets. The live
  language smoke switches the real App in both directions, verifies localized automation names,
  keeps the physical key canvas left-to-right, and proves existing sequence-step descriptions are
  immediately rebuilt in the active language instead of retaining stale English text.
- Binding-editor command-state tests prove capture cancellation is disabled while idle, invalid
  text/delay values fail closed with live guidance, sequence commands respect their 2–8 action
  bounds, and repeated async invocation is accepted only once. Capture start/cancel predicates
  now follow the current capture snapshot. Agent-dependent actions remain disabled until device
  selection is confirmed by the Agent rather than becoming briefly enabled during the selection
  race.
- Device selection now exposes localized, polite live feedback for pending, confirmed, and failed
  handshakes. A real App/Agent smoke confirms a reported device, rejects an unreported stale
  device, keeps dependent commands closed while pending, and restores the last confirmed device
  only after a fresh Agent snapshot. Superseded rapid-selection responses cannot reactivate stale
  command state.
- A real App/Agent lifecycle smoke now keeps Keyboard Designer open across Agent termination and
  restart. Disconnect cancels pending selection presentation, clears stale pressed-key state and
  disables every Agent-dependent command; reconnect restores the persisted confirmed device and
  clears the transient error without sending another selection request.
- App window ownership is explicit: closing the main window shuts down only the editor. A bounded
  process smoke closes it during an in-flight device refresh, proves the original Agent still
  answers with the committed selection, then reopens the App and verifies it reconnects to the
  same Agent process rather than launching another input owner.
- Single-instance ownership is process-tested under contention. Two near-simultaneous Agent
  launches produce exactly one responsive pipe/persistence owner, while a duplicate App exits
  within the bound and leaves the visible primary App and authoritative Agent snapshot unchanged.
- Cold start no longer chains up to twenty four-second connection attempts. Snapshot probes are
  capped at 750 ms, the responsive App exposes a complete unavailable state, and background polling
  discovers a deliberately delayed Agent, clears the transient error and confirms its process ID
  without restarting the App or launching a duplicate.
- Global mode controls now share one pending handshake. `Enable`, `Pause`, and `Disable` all lock
  together before IPC begins, rapid contradictory clicks cannot queue another request, and the
  displayed mode changes only from the returned Agent snapshot. Disconnect/reconnect testing also
  proves the last authoritative mode is retained while unavailable and no stale request is replayed.
- Capture start/cancel controls now share one pending handshake. Rapid repeated or contradictory
  clicks send one request, both controls fail closed while pending or disconnected, and capture
  state changes only from the returned Agent snapshot. A real-process reconnect smoke disconnects
  during active capture and proves recovery returns to authoritative idle state without replay.
- Binding save/delete entry points now share one pending mutation lock. Rapid repeated or
  contradictory operations send one request, all conflicting editor controls fail closed, and the
  list changes only from the returned Agent snapshot. Reconnect coverage persists one binding and
  proves it is restored once without replaying the save request.
- Device nickname/layout controls now share one pending handshake. Rapid repeated or
  contradictory clicks send one request, both controls remain closed until the Agent snapshot
  confirms the result, and reconnect coverage restores the persisted nickname and layout once
  without replaying either mutation. Nicknames exceeding the existing 64-character contract are
  rejected locally and never reach IPC.
- Manual scan now admits one request, blocks selection/identification, suspends polling, and
  discards an older in-flight poll response. Identification is one bounded session that cannot be
  restarted by repeated clicks; timeout or Agent loss clears it, and reconnect does not replay it.
- Snapshot polling is bounded to one in-flight request and an older poll cannot overwrite a newer
  foreground mode, capture, binding, device-setting, scan, or selection result. Foreground failure
  releases ownership and a later authoritative poll reconnects without replay.
- Shutdown, cancellation, timeout, and late-response tests prove App disposal remains quiet,
  transient ownership is always released, late snapshots are ignored, and `AgentClient` disposal
  cannot race a pending request-gate release into an unobserved exception.
- The freshly published portable x64 App starts its colocated Agent, reaches connected state, and
  opens Dashboard, Keyboard Designer, and AI Action Lab through UI Automation without injected key
  input. The App closes normally and the Agent accepts its validated `Shutdown` request and exits.
- The first premium-shell pass adds graphite/violet styling, persistent left navigation, a top
  connection context, and a bottom health strip without exposing deferred Phase 2+ controls.

## Guided hardware observations from this development session

The following behavior was observed interactively on the user's Windows machine. No complete
device interface path, serial number, or typed-content history is recorded here.

| Check | Evidence status | Observation |
|---|---|---|
| two physical input sources remain separate | observed | the external keyboard/numpad and laptop keyboard produced different stable local identities |
| selected-device filtering | observed | the saved action ran from the external device and did not run from the laptop/Windows keyboard |
| physical Numpad 1 distinction | observed | the selected key was captured as scan code `0x4F` and remained device-specific |
| hold/repeat suppression | observed | a three-second physical hold produced exactly one successful Agent action-completion record |
| emergency shortcut edges | observed | Enabled changed to Disabled, Disabled returned to Enabled, and a held chord changed Paused to Disabled without oscillation |
| device disconnect/reconnect | observed | unplugging removed the external-device entry and reconnecting restored it without a crash |
| typed-text action after correction | observed | repeated individual presses inserted the reviewed Persian text without the earlier duplicated trigger character |
| Keyboard Designer loading | automated and observed | the designer opens without the prior deferred-resource crash; the regression is now process-tested |
| Windows sleep/resume | observed | the existing App and Agent recovered after a normal user-initiated sleep/resume cycle and remained operational |
| fresh privacy-log inspection | verified | an isolated repository-local Agent run emitted one operational startup record with no content-root path, complete device path, secret marker, typed text, or per-key trace |
| live restart state | verified | fresh App/Agent process IDs restored the connected `VID_2516`/`PID_017F` selection, standalone-numpad layout, enabled scan-code `0x4F` Notepad binding, registered input, empty queues, and zero dropped events |
| post-restart two-keyboard action routing | passed | after the launch-path correction, one external-key press ran the saved action and three equivalent laptop-key presses ran zero actions |
| Profile/Layer hardware isolation and persistence | passed | on the laptop keyboard, physical Numpad 8 opened Notepad in the default layer and inserted the reviewed `LAYER B OK` text in the second layer; a fresh App/Agent process restored the selected profile, active layer, and both isolated bindings; queued-work invalidation remains covered by the passing automated suite |
| actual display scale and focus | verified | the responsive live window was restored at 1560×940 and 100% DPI; the Designer opened through UI Automation and every visible enabled keyboard-focusable control accepted focus |
| no Driver, certificate, elevation, or external data root | verified | all development and verification remained unelevated and repository-local |

## Acceptance decision

**Phase 1 accepted.** The selected external keyboard executes its saved action after restart, the
equivalent laptop key does not execute it, and the documented non-exclusive foreground behavior
remains an explicit Phase 1 limitation.
