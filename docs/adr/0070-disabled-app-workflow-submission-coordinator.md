# ADR 0070: Disabled App workflow submission coordinator

- Status: Accepted for staged Phase 2B implementation
- Date: 2026-07-23

## Context

The Agent now has a bounded command and gated workflow service, but the App
must never build that command from stale preview projections or permit repeated
submissions. The production preview and workflow features remain disabled and
no visible approval control is ready for review.

## Decision

Add an internal App coordinator that owns one exact reviewed
`AutomationPlanProposal`. It submits only when both
`AutomationComposerPreview` and `LocalAutomationWorkflow` gates are explicitly
enabled, the confirmation ID matches the current proposal and the proposal is
ready to save.

The coordinator maps every domain enum explicitly, creates caller-owned
plan/binding/operation IDs with zero initial revisions, and delegates only the
bounded self-versioned request through `IAgentClient`. Replacing the reviewed
proposal cancels and supersedes an in-flight request. A pending request rejects
concurrent submission. Terminal results release the retained proposal and its
transient intent text. Exceptions and Agent errors map to closed safe statuses
without exposing remote details.

This slice does not connect the coordinator to XAML or add a visible submit
command. Its production constructor reads both false-by-default future gates.

## Consequences

- Default production state sends zero workflow requests.
- Tests can explicitly enable both gates and cover exact command construction,
  stale cancellation, double-submit suppression and safe failures.
- Existing Smart Action Lab UI, protocol `v9`, media playback and Phase 1
  behavior remain unchanged.
