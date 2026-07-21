# ADR 0031: Bounded server-extracted media metadata

- Status: Accepted for disabled Community Phase B
- Date: 2026-07-22

## Context

An accepted signature, malware and decode inspection does not prove that media
duration, stream topology or dimensions satisfy product and resource limits.
Client-authored metadata cannot establish these facts.

## Decision

Record immutable server-extracted metadata bound to the exact accepted
inspection timestamp, reservation revision and quarantine object. Apply hard
absolute validation before type-specific policy. Sound clips require exactly one
audio stream, no video stream or dimensions, and at most five minutes. Video
memes require one video stream, at most one audio stream, at most two minutes,
dimensions no larger than 4096 per side and no more than 3840 by 2160 total
pixels. Rejection is the default disposition.

## Consequences

Complete but out-of-policy metadata is retained with a rejected disposition;
impossible, stale, mismatched and conflicting facts fail closed. Client commands
contain no extracted metadata. This phase performs no file read, extraction,
decode, transcode, worker, storage, route or database operation.
