# Cloud sync architecture

## Status and principles

Future design only; `CloudSyncEnabled` is false. Local automation works in Guest
Mode and remains authoritative unless the user signs in and explicitly enables
sync. Upload, Like, Follow, public profiles/collections, backup and cross-device
sync require an account.

Sync is versioned, resumable, idempotent and scoped per account. Server records
use opaque IDs, ETags/revisions, UTC timestamps and tombstones. The client keeps
a checkpoint and submits bounded changes with idempotency keys. Conflicts are
never resolved by silently replacing a newer local executable/device target.

## Syncable data

Eligible after review: automation profile names and structure, safe action
metadata, creator-owned collections, cloud media references, preferences and
explicit cloud backups. Non-syncable values include local executable paths,
absolute file paths, device handles/fingerprints, secrets/API keys, credential
material and machine-specific output-device IDs.

Machine-local dependencies serialize as versioned `UnresolvedLocalReference`
values containing a kind, opaque reference ID, safe display label and optional
expected content hash. On another machine they remain disabled until the user
selects and approves a replacement. Cloud data can never select an executable,
secret or physical device automatically.

## Conflict and deletion rules

Scalar metadata can use revision-based last-writer rules only where loss is
acceptable. Ordered collection items use stable item IDs and explicit order
updates. Automation bindings with concurrent edits surface a user-visible
conflict copy. Deletion creates a bounded tombstone so offline clients cannot
resurrect content; account deletion follows the policy in `AUTHENTICATION.md`.

Encryption in transit and at rest is mandatory, but does not make the service
zero-knowledge. Access is authorized per account/resource, exports are audited,
and logs exclude payloads, secrets and local paths. Quotas, cancellation,
retry/backoff and recovery from partial sync are required before enablement.
