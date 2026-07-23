# ADR 0069: Gated Agent-owned local workflow service

- Status: Accepted for staged Phase 2B implementation
- Date: 2026-07-23

## Context

ADR 0068 added a bounded self-versioned command but deliberately returned
`FEATURE_NOT_CONFIGURED` if a test explicitly enabled its Agent gate. The
existing application facade and SQLite adapters now need one Agent-owned
composition boundary without weakening the default-disabled production state
or introducing an App sender.

## Decision

Add a strict contract-to-domain mapper that reuses the full pipe validator,
maps every closed enum explicitly and validates the resulting inert proposal.
It retains transient intent text only long enough for exact approval; the
approved plan model and SQLite payload do not contain that text.

Add an Agent command service that constructs the existing plan repository,
draft writer, assignment service, promotion service and durable compatible
binding writer only after the handler's dedicated feature gate passes. The
service uses a fail-closed resource resolver, so application and media
references cannot resolve in this slice. Handler outcomes are mapped to a
closed set of stable safe response codes; only promoted or exact-replay
outcomes return success.

Production continues to derive the gate from the false-by-default
`LocalAutomationWorkflow` feature. The App has no sender or visible control for
this command.

## Consequences

- Disabled requests make zero workflow-service and repository calls.
- Explicit test-only enablement can exercise the existing safe Notepad/text
  persistence pipeline without adding arbitrary execution or resource access.
- Protocol `v9`, Phase 1 behavior, media playback state and existing UI remain
  unchanged.
