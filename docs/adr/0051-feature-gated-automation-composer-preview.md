# ADR 0051: Feature-gated Automation Composer preview

- Status: Accepted for staged Phase 2A implementation
- Date: 2026-07-23

## Context

ADR 0050 introduced an inert provider-neutral automation proposal boundary outside the App and
Agent. The next vertical slice needs to prove that untrusted provider output can be converted into
a reviewable UI state without adding persistence, IPC, or execution behavior and without expanding
the already large main window view model.

## Decision

Add `AutomationComposerPreview` to the closed future-feature catalog. It defaults to disabled in
production. A dedicated App view model owns transient prompt state, bounded cancellation, proposal
validation, typed preview projection, and generic provider-failure messages. The main view model
only supplies the currently confirmed physical-key context and exposes the disabled gate.

The Smart Action Lab contains a localized, scrollable preview panel behind that gate. The panel
shows typed steps, derived permissions, warnings, confidence, and missing information. It has no
save, approve, execute, file-picker, network-provider, or generated-code command. Prompt or target
changes cancel and discard in-flight output, and invalid provider output fails closed.

## Consequences

- Existing Phase 1 Smart Action behavior and binding execution remain unchanged.
- Production UI remains unchanged while the feature flag is false.
- Tests may enable the view-model boundary directly without enabling a runtime feature.
- A later ADR is required before persistence, App-Agent protocol changes, or execution conversion.
