# Next task

## Objective

Add a disabled server-owned derived-output manifest after successful processing,
without generating, reading or storing media files.

## First scope

- Define allowlisted output roles per processing profile with opaque object IDs,
  observed sizes and server-calculated SHA-256 values.
- Bind the immutable manifest to the exact completed job revision and enforce
  unique required roles plus the lease's total output-byte limit.
- Add deterministic exact replay/conflict and pure validation transitions.
- Add focused tests; no production repository or object-store implementation.

## Acceptance criteria

- Client input cannot select output roles, paths, URLs, codecs or hashes.
- Missing roles, duplicates, profile mismatch, stale revision, excessive total
  output and conflicting replay fail closed.
- No process launch, file read/write, FFmpeg, worker, queue, route, database,
  network operation, object-store call or UI exists.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Actual transcoding, thumbnails, waveform generation, moderation or publication.
- PostgreSQL, deployment, social features, Camera Kit, cloud sync, Driver,
  elevation or system installation.
