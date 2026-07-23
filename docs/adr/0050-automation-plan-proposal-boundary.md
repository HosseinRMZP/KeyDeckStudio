# ADR 0050: Proposal-only local Automation Composer boundary

- Status: Accepted for staged Phase 2A/2B implementation
- Date: 2026-07-23

## Context

The accepted local product already has device-scoped bindings, reviewed leaf actions, bounded
sequences, profiles/layers, and a deterministic Persian/English smart-action parser. Phase 2A needs
a richer natural-language workflow without duplicating those handlers or allowing prompt text to
become executable input. Phase 2B will later add a local media catalog and video playback without
requiring an account or cloud service.

## Decision

Add a provider-neutral, proposal-only model in Core and an `IAutomationPlanProvider` boundary in
Application. The first deterministic provider adapts the existing smart-action parser; it does not
replace or duplicate the parser. A proposal snapshots typed steps, an optional typed trigger,
required permissions, unresolved information, safe warnings, confidence, and a bounded preview
summary. It has no execution or persistence method.

Every provider output passes structural validation and permission derivation before a future UI may
preview it. Missing information is a valid preview state but blocks saving. Provider-authored file
paths, executable paths, shell commands, scripts, secrets, and direct execution remain impossible;
resources use opaque references selected through a reviewed UI boundary.

This first slice changes no SQLite schema, App-Agent protocol, runtime registration, UI, package, or
feature flag. Phase 2A remains outside the current UI until preview, approval, persistence, IPC, and
runtime behavior are delivered end to end. Existing Phase 1 bindings and actions remain unchanged.

## Consequences

- Current parsing and action handlers are reused rather than rewritten.
- Optional AI can later implement the same boundary but cannot execute a proposal.
- Raw intent text remains transient and must not enter logs or persistence by default.
- Application and audio proposals can expose missing picker information without inventing paths.
- Persistence and execution require later additive ADRs and compatibility tests.
