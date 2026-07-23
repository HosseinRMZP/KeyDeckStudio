# ADR 0063: Strict automation-plan binding draft storage

- Status: Accepted for staged Phase 2B implementation
- Date: 2026-07-23

## Context

The inert assignment coordinator needs optimistic, idempotent storage without placing new action
shapes into the live Phase 1 `Bindings` table. That table participates in Agent snapshots and the
version-nine protocol, which do not yet represent controlled video or media-completion waits.

## Decision

Add an unregistered `AutomationPlanBindingDraftWriter` and additive
`AutomationPlanBindingDrafts` table. One row stores exact plan identity/revision, binding identity,
physical trigger columns, assignment revision, last operation identity and a bounded version-one
JSON snapshot. Writes are transactional. Exact retries are inert, stale revisions and conflicting
operation reuse fail closed, and a unique physical-trigger index prevents ambiguous drafts.

Deserialize and revalidate every existing snapshot before making a replay or update decision.
Only action shapes emitted by the approved-plan compiler are accepted. Keep drafts separate from
live bindings and add no DI, Agent, IPC, UI or execution route.

## Consequences

- New media action shapes can be staged without silently changing the Phase 1 wire format.
- Corrupt, unknown, duplicate-property or metadata-mismatched rows stop assignment rather than
  becoming executable state.
- A later reviewed promotion boundary must revalidate a draft and explicitly address protocol and
  action persistence compatibility before it can become a live binding.
