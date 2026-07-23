# ADR 0054: Approved-plan compiler boundary

- Status: Accepted for staged Phase 2A implementation
- Date: 2026-07-23

## Context

Approved plans are inert typed data. Before any future runtime wiring, the product must prove that
supported plans can reuse existing Phase 1 binding and action types without allowing provider text
to become a path, command or executable instruction.

## Decision

Add a pure asynchronous compiler that first revalidates an `ApprovedAutomationPlan` and currently
accepts only a physical `Press` trigger. Notepad and explicit text map directly to existing
allowlisted leaf actions. Application and audio steps contain only opaque reference IDs; the
compiler asks an `IAutomationResourceResolver` for an exact expected resource kind and then applies
the existing executable/audio path policies. Missing, stale, mismatched or unsafe resources fail
closed.

One step becomes an existing leaf action. Two through eight sequential steps become the existing
flat `SequenceAction`, so all existing limits remain authoritative. Plans that cannot be represented
by that sequence model are rejected rather than reordered or weakened. The compiler creates inert
`KeyBinding` data only and performs no persistence, IPC, process launch, media playback, shell,
network or generated-code operation.

## Consequences

- Phase 2A reuses the tested Phase 1 execution model instead of duplicating handlers.
- Provider-authored paths remain impossible at the compiler boundary.
- Hold and application-start triggers remain approved-model concepts but are not compilable yet.
- A trusted local resource catalog implementation is required before file-backed plans compile.
- Runtime registration still requires a separately reviewed App-Agent slice.
