# ADR 0216: Add a controlled-reference audio action

- Status: Accepted for the disabled local-media foundation
- Date: 2026-07-30
- Depends on: ADRs 0055, 0058 and 0215

## Context

Playlist items correctly retain only opaque controlled-catalog references.
Controlled video already follows that model, but the legacy Phase 1 audio
action retains an explicitly selected filesystem path. Reusing that action for
playlist assignment would leak a resolved private path into persistence and
would skip execution-time catalog integrity validation.

## Decision

Add `PlayControlledAudioAction` with one exact `aud_` reference. Reject empty,
malformed and video references during construction.

At execution, preserve the existing disabled `LocalMediaPlayback` gate. When
disabled, fail before resolution or playback. When explicitly enabled in
tests, resolve the reference for the exact Audio kind, require a resolved
approved local audio path, check current file existence and only then delegate
to the audio player. Cancellation and playback failure remain closed outcomes.

Do not replace or reinterpret legacy `PlayAudioAction`; existing persisted
Phase 1 bindings retain their established path semantics.

## Consequences

Audio and video now both have action-level opaque-reference foundations and
resolved paths do not enter either controlled action.

Persistence, IPC, App assignment, production resolver registration and feature
activation remain separate reviewed increments. No button, automatic playback,
Driver, route, online runtime or wire-format change is added here.
