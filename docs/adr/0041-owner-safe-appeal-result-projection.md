# ADR 0041: Owner-safe appeal result projection

- Status: Accepted for disabled Community Phase B
- Date: 2026-07-22

## Context

The asset owner needs an actionable appeal result without receiving independent
reviewer identity, internal appeal/decision identifiers, the submitted statement
or any publication authority.

## Decision

Authorize only the authenticated exact owner. Bind the internal read decision to
the complete resolution snapshot: resolution ID, asset, draft revision, outcome,
reason and timestamp. Project only asset ID, revision, owner-safe outcome/reason,
resolution time and a closed next action. Map Overturned to an explicit wait for
a separate moderation action.

## Consequences

Anonymous/non-owner, missing-resolution and stale/mismatched authorization fail
closed. The projection excludes reviewer/authorization data, appeal/request/
decision IDs, owner statement, outputs, metadata, URLs, paths and credentials.
It cannot mutate the original Rejected decision or publish the Private/Pending
asset. No UI, notification, route, database, network or storage implementation
exists.
