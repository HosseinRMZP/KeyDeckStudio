# ADR 0035: Owner-editable private media metadata

- Status: Accepted for disabled Community Phase B
- Date: 2026-07-22

## Context

A private processed-media draft needs human-readable metadata before a future
moderation submission. Owner-authored text must not be able to replace trusted
processing facts, ownership, visibility or moderation state.

## Decision

Keep editable title, optional description, allowlisted category, normalized
tags, source declaration and compatible license declaration in a separate
bounded record. Only the authenticated exact owner may update a `Private` and
`Pending` draft at its exact optimistic revision. Snapshot and ordinal-sort tag
collections. Exact replay is structural and idempotent; conflicting replay
fails closed.

## Consequences

Persian and English Unicode text are accepted only in trimmed NFC form. Tags
are lowercase, distinct and restricted to Unicode letters/digits, hyphen and
underscore. Source and license are mandatory and must form an allowlisted pair.
The edit command cannot author processing facts, outputs, owner, visibility,
moderation or counters. No moderation submission, route, persistence, network,
storage or UI is implemented.
