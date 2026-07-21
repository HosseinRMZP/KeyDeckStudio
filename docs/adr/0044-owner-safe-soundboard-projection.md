# ADR 0044: Owner-safe Soundboard detail projection

- Status: Accepted for disabled Community Phase C
- Date: 2026-07-22

## Context

The exact owner needs private Soundboard details, but a stored item reference
may become stale after its asset changes. A collection read must not disclose
processing evidence or create playback and delivery authority.

## Decision

Authorize only the authenticated exact owner and bind that decision to the
collection ID, owner and revision. Before projection, copy current server-owned
asset snapshots. Project each ordered opaque asset ID only as `Available` when
its owner, `SoundClip` type, revision, `Private` visibility and `Pending`
moderation state still match; otherwise project `Unavailable`. Missing evidence
is unavailable, while duplicate or out-of-scope evidence fails closed.

## Consequences

Anonymous/non-owner and stale/retargeted decisions cannot project. The result
omits owner identity, collection/asset revisions, moderation details, outputs,
paths, URLs, credentials, reasons and playback actions. Availability is not
delivery authority. No route, database, network, storage, player or UI exists.
