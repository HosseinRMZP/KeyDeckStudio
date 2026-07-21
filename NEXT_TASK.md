# Next task

## Objective

Add the first disabled Community Phase B contract: fail-closed admission for a
private media upload request, without reading bytes or enabling Uploads.

## First scope

- Read the media/quarantine ADRs and reuse existing media contracts rather than
  creating a parallel asset model.
- Define versioned Accounts/Uploads capabilities and an owner-authenticated
  private-upload intent containing bounded declared metadata only.
- Require an active owner, private initial visibility, supported media kind and
  explicit size/MIME declarations before future quarantine admission.
- Return generic public denial and add pure validation/policy tests.

## Acceptance criteria

- Disabled defaults, unavailable accounts and non-owners authorize nothing.
- No public/unlisted publication can enter through upload admission.
- No file read/write, byte parsing, signed URL, object store, scanner, worker,
  route, database, network operation or upload UI exists.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Actual media upload, quarantine, scanning, transcoding and publication.
- PostgreSQL, deployment, social features, Camera Kit, cloud sync, Driver,
  elevation or system installation.
