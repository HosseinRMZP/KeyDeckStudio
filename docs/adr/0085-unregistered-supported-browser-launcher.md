# ADR 0085: Unregistered supported-browser Windows launcher

- Status: Accepted for staged Phase 2C implementation
- Date: 2026-07-24

## Context

The browser-launch port needs a Windows adapter without accepting arbitrary
provider-authored paths or command strings. Default-browser shell launch does
not provide a trustworthy process identity for later exact window discovery.

## Decision

Add an unregistered adapter whose public constructor reads the false
`MultiMonitorAutomation` default before resource resolution. An enabled test
seam:

- resolves the opaque reference as an Application resource;
- revalidates a fully qualified local executable with the shared allowlist;
- requires the file to exist;
- accepts only `chrome.exe`, `msedge.exe` or `firefox.exe`;
- passes `--new-window` and the normalized destination as separate
  `ProcessStartInfo.ArgumentList` values with shell execution disabled;
- returns PID and UTC start time only when both are captured for the exact
  launch operation;
- bounds resource resolution by the reviewed timeout.

Tests use fake resolution, file and process seams and launch no browser.

## Consequences

- Arbitrary executables and shell command construction remain unavailable.
- A browser that hands the request to an existing process may yield no exact
  window for this PID; later discovery then fails closed rather than guessing.
- Browser-profile isolation and full-plan sequential/parallel execution remain
  later slices.
