# ADR 0046: Bounded owner Soundboard index

- Status: Accepted for disabled Community Phase C
- Date: 2026-07-22

## Context

Archived Soundboards must remain discoverable for restore, but an owner index
does not need item, asset, revision or media-processing details. An unbounded
collection would also create an avoidable memory and response-size risk.

## Decision

Allow only the authenticated exact owner to project one to 100 validated private
Soundboard drafts. Copy input before use, require one owner and unique collection
IDs, then order newest first with collection ID as the deterministic tie-breaker.
Project only collection ID, normalized name, Active/Archived status and UTC
update time.

## Consequences

Anonymous/non-owner, mixed-owner, duplicate, empty, oversized and malformed
input fails closed. The projection omits descriptions, item IDs, asset evidence,
revisions, outputs and playback/delivery authority. This bound is an inert
contract limit, not a pagination backend. No route, database, network, storage
or UI is implemented.
