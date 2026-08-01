# ADR 0221: Agent-confirmed device selection in Quick Setup

- Status: Accepted for Phase 1
- Date: 2026-08-01

## Context

Quick Setup can capture a physical key and save a reviewed action, but a new
user still has to leave the page to select the physical keyboard first. Device
discovery, selection and confirmation already have one Agent-owned flow.

## Decision

Expose the existing bounded `Devices` collection, two-way `SelectedDevice`,
`RefreshCommand` and `DeviceSelectionStatusText` inside Quick Setup. Keep key
capture bound to the existing `StartCaptureCommand`, whose command state
requires the selected device to match the Agent-confirmed snapshot.

Do not add another discovery call, retain a second selection, optimistically
enable capture, or bypass the existing failure/reconnect state. This is a
presentation-only reuse of the reviewed Phase 1 device-selection contract.

## Consequences

- Device selection, key capture, request review and save are available on one
  page.
- A pending or failed device selection still blocks capture and persistence.
- Dashboard and Keyboard Designer continue to project the same shared state.
