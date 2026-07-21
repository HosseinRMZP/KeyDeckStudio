# Next task

## Objective

Add a disabled bounded media-processing lease after accepted extracted metadata,
without implementing a worker, decoder or transcoder.

## First scope

- Define a server-generated processing job identity and lease bound to the exact
  accepted metadata state and an allowlisted processing profile version.
- Define bounded time, memory, output-size, attempt and lease-expiry limits.
- Add deterministic creation replay/conflict and pure lease completion/expiry
  transitions with exact revisions.
- Add focused tests; no production repository or executable command surface.

## Acceptance criteria

- Client input cannot select executables, arguments, codecs or arbitrary output.
- Missing accepted metadata, stale revision, invalid limits, late completion and
  conflicting replay fail closed.
- No process launch, file read/write, FFmpeg, worker, queue, route, database,
  network operation, object-store call or UI exists.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Actual transcoding, thumbnails, waveform generation, moderation or publication.
- PostgreSQL, deployment, social features, Camera Kit, cloud sync, Driver,
  elevation or system installation.
