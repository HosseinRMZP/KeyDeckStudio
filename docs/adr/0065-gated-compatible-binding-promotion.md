# ADR 0065: Gated compatible binding promotion coordinator

- Status: Accepted for staged Phase 2B implementation
- Date: 2026-07-23

## Context

An assignment draft is not sufficient evidence for a live write: its revision may have changed,
the approved plan may have changed, and an opaque resource may resolve differently. New media
action shapes also cannot be represented by the current Phase 1 protocol.

## Decision

Add an unregistered `AutomationPlanBindingPromotionService`. Require exact reviewed draft and
plan revisions, reload both through their strict repositories, compile the current approved plan
again through the trusted resource resolver, and require structural equality with the draft.
Only bindings classified as Phase 1-compatible may reach a dedicated idempotent live-writer seam.

Return closed missing, stale, mismatch, runtime-upgrade, unsupported, writer-conflict, rejection,
applied and replay outcomes. This slice supplies no live-writer adapter and performs no DI, IPC,
UI or execution work.

## Consequences

- Stale drafts and changed local resources cannot silently become live bindings.
- Controlled video and completion waits remain blocked from protocol version nine.
- A concrete live writer must provide durable replay semantics before production registration is
  considered.
