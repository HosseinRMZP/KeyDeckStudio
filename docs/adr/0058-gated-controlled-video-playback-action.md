# ADR 0058: Gated controlled video playback action

- Status: Accepted for staged Phase 2B implementation
- Date: 2026-07-23

## Context

The local-video catalog and preview boundary admit and revalidate video bytes, but approved plans
could not represent or execute a video step. Persisting a resolved filesystem path in an action
would weaken the opaque-reference boundary and allow the bytes to change between compilation and
execution.

## Decision

Add `PlayVideo` to the typed plan, missing-information and permission models. The approved-plan
compiler resolves and validates the selected resource at compile time but emits a `PlayVideoAction`
containing only its opaque `vid_` reference. At execution time, `ProcessActionLauncher` resolves the
reference again for the exact Video kind, revalidates the MP4/WebM local path and existence, then
delegates to a one-active WPF playback host. Playback completion completes the action; cancellation,
window close, replacement and media failure return closed outcomes so a sequence cannot advance on
failure.

Add the explicit `LocalMediaPlayback` future feature with a default value of false. The production
launcher uses a rejecting resolver and the disabled gate; no App/Agent DI, persistence, IPC or UI
route can create or execute this action yet. Tests may enable the gate only with an injected trusted
resolver and fake playback host.

## Consequences

- Resolved video paths are neither persisted in plans nor stored in `PlayVideoAction`.
- Video steps naturally wait for their playback outcome before a flat sequence advances.
- Production Phase 1 behavior is unchanged because the feature is disabled and unreachable.
- Actual App/Agent registration, binding persistence, monitor targeting and user hardware/media
  verification remain separate reviewed work.
