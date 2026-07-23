# ADR 0071: Preview-to-submission lifecycle wiring

- Status: Accepted for staged Phase 2B implementation
- Date: 2026-07-23

## Context

The App has a validated Automation Composer preview and an internal submission
coordinator, but they previously had separate lifecycles. Retaining a stale
proposal after the prompt, physical key, provider result, or view lifetime
changed could allow a later approval to refer to content no longer on screen.

## Decision

`MainViewModel` owns the submission coordinator and gives the preview view model
a narrow proposal-change callback. A validated preview publishes its exact
typed proposal. Starting replacement generation, changing the prompt or target
key, invalid provider output, cancellation, failure, and disposal clear the
previous reviewed proposal. The preview keeps no second proposal copy solely
for this wiring.

Both production feature gates remain false. This change exposes no submit
command or XAML control and enables no media playback.

## Consequences

- The coordinator can only retain the proposal represented by the current
  validated preview.
- Closing the App clears transient user intent before disposing the coordinator.
- Explicit approval and visible submission remain a separate gated slice.
