# ADR 0038: Owner-safe moderation result projection

- Status: Accepted for disabled Community Phase B
- Date: 2026-07-22

## Context

The asset owner needs an actionable moderation result without receiving private
reviewer identity, authorization facts, internal intake identifiers or delivery
authority.

## Decision

Authorize only the authenticated exact owner. Bind the internal read decision to
the exact decision ID, asset, draft revision, outcome, reason and timestamp.
Project only asset ID, reviewed revision, Approved/Rejected outcome, owner-safe
reason, decision time and a closed next-action classification. Approval maps to
an explicit no-automatic-action result.

## Consequences

Anonymous/non-owner, missing-decision and stale/mismatched authorization fail
closed. The projection excludes reviewer and authorization IDs, request/intake
IDs, outputs, metadata, paths, URLs, credentials and visibility. It cannot
publish or mutate the nested Private/Pending asset. No UI, route, database,
network, storage or notification implementation exists.
