# ADR 0073: Double-gated Composer approval control

- Status: Accepted for staged Phase 2B implementation
- Date: 2026-07-23

## Context

The approval interaction is tested but has no presentation. A future visible
control must not bypass its exact-ID command, display transport errors, or
appear when only the proposal-preview experiment is enabled.

## Decision

Add a compact confirmation panel inside the existing Automation Composer
preview. It binds only to `LocalAutomationWorkflowApprovalViewModel`, projects
its closed state through localized resources, and invokes its single
confirmation command. The panel is visible only when both
`AutomationComposerPreview` and `LocalAutomationWorkflow` are enabled.

Both production defaults remain false. The existing preview layout, protocol,
runtime actions and media playback are unchanged.

## Consequences

- No approval control appears in the production App.
- A future explicitly enabled build receives localized, accessible status and
  exact-proposal confirmation without new command logic in XAML.
- Runtime enablement and end-to-end hardware acceptance remain separate work.
