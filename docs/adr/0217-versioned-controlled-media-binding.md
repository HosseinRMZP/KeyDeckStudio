# ADR 0217: Version controlled-media binding persistence and IPC

- Status: Accepted for the disabled local-media foundation
- Date: 2026-07-30
- Depends on: ADRs 0058, 0066 and 0216

## Context

Controlled audio and video actions retain opaque references, but the live
binding table, snapshots and IPC protocol understood only legacy path-based
audio and Phase 1 actions. Adding an App control before those boundaries could
either discard the media kind, accept a mismatched reference or leak a resolved
path.

## Decision

Advance local IPC to protocol version 10 and an isolated `Agent.v10` pipe. Add
one root-only `ControlledMedia` binding shape containing both
`MediaReferenceId` and `MediaKind`. Require the exact lowercase 32-hex `aud_`
or `vid_` prefix to match the declared kind and reject every unrelated action
payload. Controlled media remains unavailable inside sequences.

Persist controlled bindings in the existing bounded action column as
`media-v1:audio:{aud-reference}` or `media-v1:video:{vid-reference}`. Recreate
the corresponding controlled action on every load. Keep the legacy path-based
audio format and its reader unchanged.

The Agent accepts the new save request and returns the same kind/reference in
snapshots. It does not resolve bytes during assignment and does not activate
playback.

## Consequences

No resolved media path crosses IPC or enters new binding persistence. A
mismatched kind/reference fails before Agent handling, and corrupt persisted
payloads fail closed.

Protocol v9 and v10 use different pipe names, preventing accidental mixed-peer
communication. App assignment UI, production resolver registration and manual
playback acceptance remain follow-up increments. No Driver, route, online
runtime or automatic playback is added.
