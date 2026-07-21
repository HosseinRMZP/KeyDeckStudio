# Next task

## Objective

Add a disabled server-owned quarantine-completion receipt and pure reservation
transition without reading media bytes or creating storage infrastructure.

## First scope

- Define a versioned completion receipt bound to an active reservation, opaque
  quarantine object ID, observed byte count and server-calculated SHA-256 hash.
- Keep client MIME/extension declarations separate from future detected facts.
- Require exact reservation revision, completion before expiry and deterministic
  replay/conflict behavior before releasing reservation quota.
- Add pure validation/transitions and focused tests; no production repository.

## Acceptance criteria

- Client-authored commands cannot claim detected MIME, malware or scan results.
- Mismatched owner/reservation, stale revision, late completion and conflicting
  replay fail closed.
- No file read/write, byte parsing, signed URL, object-store call, scanner,
  worker, route, database, network operation or upload UI exists.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Actual transfer verification, scanning, transcoding, moderation or publication.
- PostgreSQL, deployment, social features, Camera Kit, cloud sync, Driver,
  elevation or system installation.
