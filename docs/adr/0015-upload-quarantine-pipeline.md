# ADR 0015: All uploads pass through quarantine

- Status: Accepted for Community Phase B
- Date: 2026-07-20

## Context

Extensions and client MIME claims cannot establish that user media is safe or
decodable.

## Decision

Upload only to a non-public quarantine object through a bounded signed session.
Before publication, independently enforce quotas, size, extension, signature,
detected MIME, malware scan, bounded decode, metadata extraction, transcoding,
derived assets, hashes and moderation. Reject active/executable content, HTML,
SVG and scripts in the MVP. Transitions are idempotent and audited.

## Consequences

Uploads are asynchronous and may fail after transfer. Workers need sandbox and
resource limits; publication cannot point at quarantine objects.
