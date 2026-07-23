# ADR 0052: Approved automation snapshot and optimistic write contract

- Status: Accepted for staged Phase 2A implementation
- Date: 2026-07-23

## Context

The proposal and gated preview slices intentionally retain transient user text and cannot be
persisted or executed. Saving requires a separate trust-boundary object that represents the exact
reviewed proposal, rejects stale confirmation, and can later be stored without treating local data
as trusted input.

## Decision

An explicit approval operation must match the exact proposal ID and accept only a structurally
valid proposal with no missing information. It copies the trigger, typed steps, opaque resource
references, execution policy, derived permissions, and safe warnings into an immutable
`ApprovedAutomationPlan`. Raw intent text, provider summary, confidence, and validation messages
are deliberately omitted.

Define `IAutomationPlanRepository` as an inert asynchronous boundary. Writes carry a unique
operation ID and expected revision. A pure transition defines create, next revision, exact replay,
stale revision, and conflicting replay behavior. Approved snapshots are revalidated on every write
and stored snapshot check. This slice provides no repository adapter, SQLite migration, IPC,
runtime conversion, UI approval button, or execution behavior.

## Consequences

- Approval cannot silently target a proposal that changed after preview.
- Exact retries are idempotent while operation-ID reuse with changed content fails closed.
- Future persistence implementations must atomically follow the shared transition.
- Persisted data remains untrusted and must pass approved-plan validation when loaded.
- A later ADR is required for the concrete SQLite schema and compatibility migration.
