# Next task

## Objective

Add a disabled private processed-media asset draft after a valid derived-output
manifest, without publication, moderation execution or public delivery.

## First scope

- Define a server-owned draft bound to the exact manifest, owner, existing media
  taxonomy and required opaque derived-output references.
- Force initial visibility to Private and moderation to Pending; exclude public
  URLs, counters and client-authored processing facts.
- Add optimistic revision, deterministic creation replay/conflict and pure
  validation transitions.
- Add focused tests; no production repository or transport.

## Acceptance criteria

- A draft cannot start Public/Unlisted, Approved or Published.
- Owner/type/manifest mismatch, missing output references, stale revision and
  conflicting replay fail closed.
- No file operation, moderation service, route, database, network operation,
  object-store call, public URL or UI exists.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Public discovery, moderation execution, publication, downloads or social data.
- PostgreSQL, deployment, Camera Kit, cloud sync, Driver, elevation or system
  installation.
