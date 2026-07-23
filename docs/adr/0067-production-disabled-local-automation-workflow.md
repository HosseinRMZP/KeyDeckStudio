# ADR 0067: Production-disabled local automation workflow facade

- Status: Accepted for staged Phase 2B implementation
- Date: 2026-07-23

## Context

The proposal, approval, plan repository, assignment and promotion boundaries are individually
safe, but a future UI must not reorder them or persist provider output before exact confirmation.

## Decision

Add an unregistered `LocalAutomationWorkflow` application facade. It requires an exact confirmed
proposal ID plus caller-owned plan, binding and operation identities. It performs explicit
approval, optimistic plan save, assignment, and gated promotion in that order, stopping at the
first closed non-success outcome. Compatible plans may be promoted through the reviewed writer;
media-runtime plans remain stored as drafts requiring an upgrade.

The facade does not create proposals, execute actions, register itself in production DI, change
IPC or expose a production UI. Add the `LocalAutomationWorkflow` future feature with its safe
default fixed to false.

## Consequences

- A future UI receives one safe orchestration entry point without hidden code execution.
- Exact retry identifiers make the whole local persistence workflow replay-safe.
- Enabling this facade remains a separate, explicit feature-gated App/Agent decision.
