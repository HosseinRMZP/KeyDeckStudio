# Next task

## Objective

Add disabled server-owned quarantine-inspection facts and a pure inspection gate
without reading media bytes or integrating a scanner/decoder.

## First scope

- Define versioned facts bound to an exact quarantined reservation revision.
- Keep detected MIME, signature match, malware outcome and bounded decode
  viability server-owned and separate from client declarations.
- Add deterministic exact replay, conflict, stale-revision and fail-closed
  transition behavior.
- Add pure validation/transitions and focused tests; no production repository.

## Acceptance criteria

- Client-authored commands cannot claim inspection results.
- Mismatched owner/reservation, stale revision, incomplete facts and conflicting
  replay fail closed.
- No file read/write, byte parsing, scanner, decoder, FFmpeg, worker, route,
  database, network operation, object-store call or UI exists.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Actual scanning, decoding, transcoding, moderation or publication.
- PostgreSQL, deployment, social features, Camera Kit, cloud sync, Driver,
  elevation or system installation.
