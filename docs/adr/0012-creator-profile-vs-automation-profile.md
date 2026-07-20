# ADR 0012: Separate creator and automation profiles

- Status: Accepted for future Community phases
- Date: 2026-07-20

## Context

The word Profile can mean a local device/action configuration or a public social
identity. Sharing one model would leak machine-local data and couple unrelated
lifecycles.

## Decision

Use `AutomationProfile` only for local device, key, binding, layer and action
state. Use `CreatorProfile` only for account identity, biography, content,
collections and social projections. IDs, persistence, permissions and sync
contracts are distinct. New domain code may not use unqualified `Profile`.

## Consequences

Cloud sync requires explicit mapping and unresolved local references. Existing
Phase 1 UI wording can migrate incrementally; no broad refactor occurs now.
