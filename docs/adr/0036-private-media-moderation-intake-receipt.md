# ADR 0036: Private media moderation-intake receipt

- Status: Accepted for disabled Community Phase B
- Date: 2026-07-22

## Context

An owner-completed private draft needs an immutable handoff boundary before any
future moderation review. Creating that boundary must not imply queue placement,
approval, publication or public delivery.

## Decision

Allow only the authenticated exact owner to submit a `Private`/`Pending` draft
with valid editable metadata at its exact optimistic revision. Bind a
server-owned receipt to one idempotency request, asset, owner, media type,
manifest, completed job revision, processed-output snapshot, editable-metadata
snapshot and timestamps. Snapshot mutable collections. Exact replay returns the
existing receipt; a different receipt or request fails closed.

## Consequences

Missing metadata, non-owner access, stale revisions, changed output or metadata
snapshots and invalid timelines cannot create a receipt. The draft remains
`Private` and moderation remains `Pending`. The receipt has no reviewer,
decision, queue, priority, public URL or delivery counter. No moderator service,
route, database, network, object-store operation or UI is implemented.
