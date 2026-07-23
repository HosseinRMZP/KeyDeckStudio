# ADR 0072: Disabled explicit workflow approval model

- Status: Accepted for staged Phase 2B implementation
- Date: 2026-07-23

## Context

The current validated preview can populate the submission coordinator, but a
future UI still needs a bounded interaction state that distinguishes review,
explicit confirmation, submission, stale replacement and closed failure
outcomes. Calling the coordinator directly from XAML would make duplicate and
stale interactions harder to reason about.

## Decision

Add an internal App approval view model owned by `MainViewModel`. It retains
only the current proposal ID and readiness state, while the coordinator remains
the sole owner of the typed proposal. Explicit confirmation submits that exact
ID. A pending confirmation cannot be repeated, preview replacement supersedes
the old result, and all coordinator outcomes map to a closed enum without
transport detail.

The model is enabled only when both existing future gates are true. Production
defaults remain false and this slice adds no XAML control.

## Consequences

- Future UI binding has one command and a bounded status surface.
- Duplicate clicks cannot produce duplicate Agent requests.
- Prompt/key changes immediately invalidate the confirmation target.
- Visible approval, runtime enablement and media playback remain separate
  decisions.
