# Phase 2C manual verification

This procedure is explicit, local, non-persistent and does not enable Phase 2C
inside the normal App or Agent.

## Preconditions

1. Connect and enable at least two displays in Windows Display Settings.
2. Keep both displays in Extend mode.
3. Save work in existing browser windows. Closing the selected browser gives
   the exact launched-process check its strongest first run.
4. Run from the repository root without elevation.

## Safe preview

```powershell
.\tools\scripts\Run-Phase2C-Verification.ps1 -Parallel
```

Verify that:

- two through four expected displays are listed;
- every row has a different `https://example.com/?keydeck-monitor=N` address;
- the final line says no browser or window was changed.

## Explicit execution

Only after reviewing that preview:

```powershell
.\tools\scripts\Run-Phase2C-Verification.ps1 -Parallel -Execute
```

Expected result:

- one new browser window opens for every preview row;
- each window is maximized on its exact listed monitor;
- the console reports `Plan result: Completed`;
- every step reports `Completed`.

If the result is `WindowNotFound`, close all instances of the selected browser
and retry once. Record the closed status if it still fails; do not weaken exact
PID/window matching or use UI Automation as a workaround.

## Acceptance evidence

Record:

- number of active monitors;
- selected browser filename;
- sequential or parallel policy;
- final closed plan/step statuses;
- whether every window appeared on the exact expected monitor.

Do not record executable paths, monitor IDs, window titles or browsing content.

## Current evidence

On 2026-07-24 the user-approved single-monitor execution completed with exit
code 0 using `chrome.exe` and sequential policy. The user visually confirmed
that a new Chrome window opened and was maximized on the active display.

The machine had only one active monitor and the user confirmed that no second
monitor was available. Therefore this proves the real launch, exact-window
discovery and placement path for one display, but it is not multi-monitor
hardware acceptance. Two-monitor parallel placement remains untested rather
than inferred.
