# ADR 0045: Private Soundboard archive lifecycle

- Status: Accepted for disabled Community Phase C
- Date: 2026-07-22

## Context

An owner needs a reversible way to hide a private Soundboard without deleting
the collection or its referenced SoundClip assets. Archive state must remain
consistent with optimistic edits and owner projections.

## Decision

Add Active/Archived lifecycle state to the private Soundboard draft. Archive
and restore require the authenticated exact owner, collection ID, exact current
revision, unique request ID, and a strictly later UTC timestamp. Each successful
transition increments the shared collection revision. Exact replay is
idempotent and conflicting request reuse fails closed. Archived drafts cannot
be edited or projected as owner details; restore clears the current archive
timestamp.

## Consequences

Anonymous/non-owner, target mismatch, stale revision, same-state transition and
non-forward time make no mutation. Item references are retained unchanged and
no media asset is deleted. This is reversible archive state, not permanent
deletion, retention processing, playback or publication. No route, database,
network, storage or UI is implemented.
