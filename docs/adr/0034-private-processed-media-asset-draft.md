# ADR 0034: Private processed-media asset draft

- Status: Accepted for disabled Community Phase B
- Date: 2026-07-22

## Context

Validated derived outputs need one owner-bound asset identity before future
editable metadata or moderation, but processing success must not imply public
visibility, approval or publication.

## Decision

Create a server-owned draft bound to the exact manifest ID, creation timestamp,
completed job revision, owner and existing media type. Snapshot exactly three
opaque role/object references from the manifest. Every initial draft is forced
to `Private`, moderation `Pending` and optimistic revision one. Reordered exact
replay is idempotent; conflicting replay fails closed.

## Consequences

Public, Unlisted, Approved and Processing initial states are invalid. Owner,
type, manifest, revision and output-reference mismatches fail closed. The draft
contains no URL, path, content hash, social counter or client-authored processing
fact. No publication, moderation execution, route, database, storage call or UI
is implemented.
