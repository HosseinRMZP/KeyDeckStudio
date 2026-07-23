# ADR 0064: Inert binding-draft read and compatibility boundary

- Status: Accepted for staged Phase 2B implementation
- Date: 2026-07-23

## Context

Stored assignment drafts must be inspectable without treating them as live bindings. Existing
Phase 1 persistence and protocol support launch, audio, text, website and bounded legacy sequence
steps, but do not represent controlled video or media-completion waits.

## Decision

Add a strict `IAutomationPlanBindingDraftReader` that returns a typed draft only after the storage
adapter revalidates relational metadata and the complete versioned snapshot. Add a pure
compatibility policy with three closed outcomes: compatible with Phase 1, requires the local-media
runtime/protocol upgrade, or unsupported.

This boundary performs no promotion, persistence mutation, execution, DI registration, IPC or UI
work. New video and completion shapes are explicitly separated from the existing live contract.

## Consequences

- A later promotion service can reject incompatible drafts before touching live bindings.
- Corrupt rows cannot be projected as reviewed automation.
- Compatibility is an explicit policy decision rather than an exception discovered during Agent
  snapshot creation.
