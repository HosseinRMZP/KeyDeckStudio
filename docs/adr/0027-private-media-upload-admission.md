# ADR 0027: Private media-upload admission

- Status: Accepted for disabled Community Phase B
- Date: 2026-07-21

## Context

Future upload setup needs a narrow pre-quarantine gate without duplicating the
existing media taxonomy or treating client MIME/extension claims as truth.

## Decision

The inert Identity policy references `KeyDeckStudio.Core.Future` media type and
visibility enums. Accounts and Uploads must both be enabled; the authenticated
active owner must match the intent; initial visibility must be Private. Admit
only exact initial audio/video extension-to-MIME pairs within declared size
limits. Return one generic public denial for every failure.

## Consequences

Identity now depends inward on Core solely for shared future taxonomy; Core
remains independent, and App/Agent do not reference Identity. Every declaration
is still untrusted and must be independently verified after transfer. This phase
adds no upload session, file access, object key, signed URL, storage, worker,
route, database or enabled feature.
