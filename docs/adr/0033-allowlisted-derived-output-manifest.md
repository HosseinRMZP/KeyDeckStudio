# ADR 0033: Allowlisted derived-output manifest

- Status: Accepted for disabled Community Phase B
- Date: 2026-07-22

## Context

A successful processing status does not identify which derived artifacts were
produced or prove that their count and total size remained within the lease.
Client-selected output roles or locations would cross the processing boundary.

## Decision

Record an immutable server-owned manifest bound to the exact successfully
completed job revision and allowlisted profile. Each profile requires exactly
three distinct roles. Every descriptor contains only an opaque object ID,
server-observed size and lowercase server-calculated SHA-256. Object IDs and
roles must be unique and total observed bytes must not exceed the snapshotted
lease limit. The transition snapshots the collection before storage.

## Consequences

Missing, duplicate, mismatched, stale, oversized and conflicting manifests fail
closed. No client command contains output roles or hashes, and no contract
contains an object key, path, URL or codec. This phase creates no file, derived
artifact, process, worker, queue, storage operation, route or database record.
