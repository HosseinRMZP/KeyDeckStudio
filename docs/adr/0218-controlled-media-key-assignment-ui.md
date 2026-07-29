# ADR 0218: Assign selected controlled media to a physical key

- Status: Accepted for the local desktop product
- Date: 2026-07-30
- Depends on: ADRs 0215 and 0217

## Context

Protocol v10 and persistence can safely retain controlled media, but users
could not invoke that boundary from the Media Library. Assignment must reuse
the physical keyboard/key review already owned by Keyboard Designer and must
not imply that the still-disabled playback runtime is active.

## Decision

Add separate assignment controls for the selected private-library item and the
selected playlist item. Both delegate to the existing `MainViewModel`
selection, build one `ControlledMedia` binding over the exact selected scan
code, device and transition, and submit `SaveControlledMediaBinding`.

Enable each control only when its corresponding media item is selected and the
assignment delegate is configured. If no connected device and physical key are
selected, fail without sending a request. On success, refresh the normal Agent
snapshot and show the binding as controlled media with playback pending.

Display localized help that assignment is persisted now but playback remains
disabled until separate media acceptance is complete.

## Consequences

Users can organize and assign real opaque media references without exposing
catalog paths. Assignment overwrites the selected physical key through the
same one-binding-per-key transaction as other actions.

Pressing the key still returns the disabled playback outcome. Resolver
registration, opt-in activation and manual audio/video hardware acceptance
remain the next increment. No Driver, route, online runtime or automatic
playback is added.
