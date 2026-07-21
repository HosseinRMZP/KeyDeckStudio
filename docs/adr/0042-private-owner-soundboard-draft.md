# ADR 0042: Private owner-only Soundboard draft

- Status: Accepted for disabled Community Phase C
- Date: 2026-07-22

## Context

Phase C needs a first collection boundary without enabling playback, sharing,
storage, routes or UI. Client-declared item order and media type are untrusted,
and mutable input collections must not alter retained state after validation.

## Decision

Represent a Soundboard draft as a Private, exact-owner collection containing
one to 64 unique opaque `SoundClip` asset references. Positions are zero-based,
contiguous and retained in canonical order. Name and optional description are
trimmed, NFC-normalized bounded plain text. Saves require authenticated owner
identity, exact optimistic revision, UTC time and deterministic request replay;
retained item collections are snapshotted.

## Consequences

Anonymous/non-owner, stale revision, target mismatch, malformed text, empty,
duplicate, gapped, non-SoundClip and conflicting replay inputs fail closed. The
contract contains no media bytes, paths, URLs, credentials, playback actions,
social counters or publication authority. Asset eligibility still needs a
separate server-owned proof before any future production use. No player,
sharing, route, database, network, storage or UI implementation exists.
