# ADR 0059: Bounded media completion wait

- Status: Accepted for staged Phase 2B implementation
- Date: 2026-07-23

## Context

Existing Phase 1 audio playback intentionally returns after starting, so a sequence cannot express
“play audio, wait until it finishes, then continue.” Changing `PlayAudioAction` to block would alter
existing bindings. An unbounded wait could also occupy the action queue indefinitely.

## Decision

Add a separate `WaitForMediaCompletionAction` with an explicit 100 ms to 120 s boundary. Extend the
typed plan/compiler with a parameterless wait step whose existing step timeout becomes the action
timeout. The validator accepts it only immediately after a `PlayAudio` step in the first flat
sequential model; the wait adds no new permission.

Extend the audio-player boundary to retain the latest one-active session completion and report
completed, failed, canceled or no-active-session outcomes. Starting another audio session cancels
the earlier one. The launcher uses a linked timeout, stops audio after cancellation/timeout, and
maps every outcome into the existing stop-on-failure sequence semantics. Keep this action behind
the default-disabled `LocalMediaPlayback` gate and outside production persistence, IPC and UI.

## Consequences

- Existing `PlayAudioAction` remains immediate and backward compatible.
- A reviewed future sequence can wait deterministically before its next step.
- Timeout, failure, replacement and cancellation cannot silently advance a sequence.
- Video already completes its own action; a separate video wait is intentionally unnecessary.
