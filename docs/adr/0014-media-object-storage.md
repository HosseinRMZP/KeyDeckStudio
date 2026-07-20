# ADR 0014: Media bytes live in object storage

- Status: Accepted for Community Phase B
- Date: 2026-07-20

## Context

Large untrusted media is unsuitable for relational database blobs and requires
independent quarantine, processing, delivery and lifecycle controls.

## Decision

Store bytes in S3-compatible object storage under randomized keys. PostgreSQL
stores versioned metadata, hashes and object references only. Separate
quarantine/original/processed delivery boundaries and grant each service the
minimum object permissions. Clients use short-lived scoped signed URLs.

## Consequences

Deletion, backup, replication, orphan cleanup and consistency need jobs and
audits. Possession of an object key is never authorization.
