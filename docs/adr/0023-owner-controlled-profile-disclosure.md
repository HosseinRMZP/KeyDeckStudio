# ADR 0023: Owner-controlled Creator Profile disclosure

- Status: Accepted for disabled Community Phase A
- Date: 2026-07-21

## Context

Country and social links are optional public data. Passing transient flags into
projection is insufficient for durable consent, ownership and concurrent edits.

## Decision

Store disclosure choices separately as server-owned, versioned state. Only an
authenticated matching owner may create or update it. Writes compare an exact
optimistic revision atomically; missing state means neither category is public.
Public projection consumes this state but never exposes its owner or revision.

## Consequences

Future persistence must enforce owner authentication and revision comparison in
one transaction. Anonymous and non-owner writes fail without mutation. This
phase provides contracts, pure validation and a test-local repository only; it
adds no settings UI, endpoint, database or enabled Community behavior.
