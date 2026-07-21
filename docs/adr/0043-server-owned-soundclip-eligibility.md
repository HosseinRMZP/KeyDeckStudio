# ADR 0043: Server-owned SoundClip eligibility for Soundboards

- Status: Accepted for disabled Community Phase C
- Date: 2026-07-22
- Supersedes: the deferred asset-eligibility consequence in ADR 0042

## Context

A client-declared `SoundClip` type cannot prove that an opaque asset exists, is
owned by the Soundboard owner, remains usable, or matches the requested asset
revision. Collection membership must not become media-delivery authority.

## Decision

Require the internal Soundboard save transition to receive a complete server
snapshot of processed-media drafts for every requested item. Copy and validate
those snapshots, require an exact asset set, owner, `SoundClip` type, `Private`
visibility, `Pending` moderation state and positive exact revision. Persist the
revision binding on each item. Exact request replay is resolved from retained
state and does not depend on a later asset lookup.

`ExpectedAssetRevision` is an additive property on the disabled, unpersisted
Phase C item contract. Zero fails closed. The internal transition signature is
changed before any route, adapter or UI consumes it.

## Consequences

Missing, duplicate, stale, mixed-owner and non-SoundClip evidence fails closed
without a collection mutation. The server evidence collection is snapshotted;
no output reference, byte, path, URL, credential, playback action or delivery
authority enters the collection. Current availability must still be checked by
any future read/use projection. No route, database, network, storage or UI is
implemented.
