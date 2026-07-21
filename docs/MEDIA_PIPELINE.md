# Media and upload pipeline

## Status and storage boundary

Future Community Phase B design only. `UploadsEnabled` is false. File bytes never
enter PostgreSQL; it stores validated metadata and randomized object keys.
Original, quarantine, processed, preview, thumbnail and waveform objects live in
separate S3-compatible storage prefixes/buckets with least-privilege service
identities and lifecycle rules.

## Media contract

`MediaAsset` schema version 1 contains ID, OwnerID, Type, Title, Description,
bounded Tags/Category, Visibility, ModerationStatus, CopyrightStatus,
LicenseType, SourceDeclaration, Duration, Width, Height, detected MimeType,
original/processed sizes, SHA-256 ContentHash, Preview/Thumbnail/Waveform asset
IDs, projected Download/Use/Like/Save/Report counts, and Created/Updated/
Published UTC timestamps. Derived assets link to their source and processing
version. Object keys and internal scan data are not public URLs.

## Upload state machine

```text
Requested -> Uploading -> Quarantined -> Scanning -> Processing
          -> PendingModeration -> Approved -> Published
                         \-> Rejected | Quarantined | Removed
```

1. Authenticated client requests a bounded upload session with declared type,
   size and digest intent.
2. API enforces account/storage/daily quotas and returns a short-lived signed
   URL limited to one randomized quarantine object.
3. Object completion is verified server-to-server; client claims are not trust.
4. Worker checks size, extension allow-list, signature/magic bytes, detected
   MIME, forbidden active content and malware-scanner result.
5. A sandboxed/bounded decoder extracts metadata and validates duration,
   dimensions, stream count and decode viability.
6. FFmpeg or an equivalent isolated worker transcodes only approved profiles;
   it emits thumbnail/waveform/preview assets and content hashes.
7. Policy/moderation decides publication. Only processed approved objects move
   to the serving boundary; quarantine objects are never publicly addressable.

Every transition is conditional/idempotent and audited. Jobs have time, CPU,
memory, output-size and retry limits; poison jobs move to operator review.
Signed download URLs are short-lived, scoped and generated only after
authorization/moderation checks.

The first disabled Phase B contract now covers only step 1 admission. Accounts
and Uploads must both be enabled, the authenticated caller and active account
must match the declared owner, and initial visibility must be Private. The
initial allowlist accepts only short audio (`MP3`, `OGG`, `WAV`) and video meme
(`MP4`, `WebM`) extension/MIME pairs with declared size limits. These remain
untrusted claims for future independent verification. No file, object key,
signed URL, byte stream, quarantine record or worker exists.

An additive disabled reservation contract now follows successful admission.
Each short-lived reservation binds one request, opaque reservation ID, owner and
snapshotted declaration while atomically consuming per-owner active-count and
declared-byte quota. Exact replay is idempotent; conflicting replay and
concurrent over-quota requests fail closed. Cancellation and expiry release
quota atomically. The only repository is a test fake and stores no transfer
location.

A pure server-owned completion receipt now models the boundary after a future
transfer reaches private quarantine. It binds an opaque quarantine object ID,
server-observed byte count and server-calculated SHA-256 to the exact active
reservation revision before expiry. The observed size must exactly match the
reservation. First completion releases reserved quota once, exact replay does
not release it again, and conflicting replay fails closed. This receipt contains
no detected MIME, malware or decode claim; no bytes, storage call, route, worker
or production repository exists.

The next disabled boundary records immutable server-owned inspection facts
against the exact quarantined reservation revision and object ID. Detected MIME,
signature agreement, malware outcome and bounded decode outcome are independent
from client declarations. Eligibility for later processing requires exact MIME
agreement, matching signature, a clean scan and valid decode. Missing, failed,
unsafe, stale and conflicting facts fail closed. The implementation is a pure
gate and does not inspect files or integrate any scanner or decoder.

After an accepted inspection, immutable server-extracted metadata binds to the
exact inspection timestamp, reservation revision and quarantine object. Sound
clips require one audio stream, no video dimensions and at most five minutes.
Video memes require one video stream, at most one audio stream, at most two
minutes and dimensions bounded to a 4K-class pixel budget. Exact replay is
idempotent; impossible, stale, mismatched and conflicting facts fail closed.
No extractor or decoder is implemented.

Accepted metadata may now produce a pure server-owned processing lease with one
of two allowlisted versioned profiles. The lease snapshots strict execution
time, memory, derived-output size, attempt and expiry limits. Completion before
expiry and server expiry use exact revisions and deterministic replay. Contracts
contain no executable, arguments, codec or output location, and no worker,
process, queue or operating-system sandbox is implemented.

A successful lease may now receive an immutable server-owned derived-output
manifest. Each profile requires exactly three allowlisted roles with distinct
opaque object IDs, observed sizes and server-calculated SHA-256 values. The total
must remain within the lease's output-byte limit, and input collections are
snapshotted before retention. Exact replay is idempotent; missing, duplicate,
stale, mismatched and conflicting manifests fail closed. No artifact is created
or stored.

A valid manifest may now produce a server-owned processed-media asset draft.
The draft binds the exact owner, existing media type, manifest, completed job
revision and all opaque output references. Its only initial state is Private,
moderation Pending and revision one. Exact replay is deterministic and input
references are snapshotted. The draft has no public URL, counters or publication
transition, and no persistence or UI exists.

The authenticated exact owner may now attach bounded editable metadata to that
Private/Pending draft at an exact optimistic revision. Title, optional
description, allowlisted category, normalized Persian/English tags and a
compatible source/license declaration are kept separate from trusted processing
facts. Mutable tag input is snapshotted, structural replay is deterministic and
conflict fails closed. The edit cannot change outputs, owner, visibility,
moderation or counters, and no submission, persistence, route or UI exists.

An owner-completed draft may now produce an immutable server-owned moderation-
intake receipt. The authenticated exact owner and optimistic revision must match,
and the receipt snapshots the exact asset, manifest/job binding, processed
outputs and editable metadata. Exact replay is idempotent and any changed
request, output or metadata fails closed. The draft stays Private/Pending; no
queue placement, review decision, publication, persistence, route or UI exists.

An exact intake may now receive one immutable server-owned review decision from
a trusted reviewer context. Only Approved or Rejected outcomes and compatible
allowlisted reason codes are accepted. The decision binds the exact intake,
asset and submitted revision; exact replay is idempotent and conflict fails
closed. Owner commands cannot author review facts. Approval still leaves the
asset Private/Pending and creates no publication or delivery authority.

The authenticated exact owner may now receive a narrowly allowlisted review
projection. Its authorization is bound to the exact decision, draft revision,
outcome, reason and timestamp. The result contains only asset ID, reviewed
revision, Approved/Rejected, an actionable safe reason, decision time and a
closed next action. Reviewer/intake internals and delivery facts are excluded;
an approved result explicitly performs no automatic action or publication.

The authenticated exact owner may now record one bounded appeal against an
exact Rejected result. Binding uses the visible asset, reviewed revision, reason
and decision time; the owner statement is trimmed NFC plain text capped at 1,000
characters. The server receipt remains Pending and exact replay is deterministic.
Creating it does not reverse the decision or change Private/Pending state, and
no appeal review, notification, persistence, route or UI exists.

One trusted human reviewer distinct from the original reviewer may now record an
immutable appeal resolution. The resolution binds the exact Pending appeal,
original Rejected decision, asset/revision and timestamps. Only Upheld,
Overturned or NeedsMoreInformation with compatible closed reasons validate.
Exact replay is deterministic. The original records and Private/Pending asset
remain unchanged, and Overturned creates no publication or delivery authority.

The authenticated exact owner may now receive an allowlisted appeal-result
projection bound to the complete immutable resolution snapshot. It returns only
asset ID, reviewed revision, Upheld/Overturned/NeedsMoreInformation, a safe
reason, resolution time and a closed next action. Reviewer and internal IDs,
owner statement and processing/delivery facts are excluded. Overturned explicitly
awaits a separate moderation action and does not mutate or publish the asset.

## Initial format policy

Start narrower than the UI vision: allowlisted short audio plus MP4/WebM video
profiles with explicit maximum size/duration. Validate extension, MIME and magic
bytes independently. Reject executables, archives, HTML, SVG, scripts, macros,
polyglots and unexpected extra streams. Randomize names and never execute or
serve user filenames as paths.

Sound processing may provide preview, waveform, normalization, bounded trim and
fade parameters while retaining the original for authorized reprocessing.
Video processing generates safe thumbnails/previews and records loop, mute,
volume, fit/aspect, overlay position and monitor/OBS intent as declarative
metadata—not executable commands.

## Sounds and video product behavior

Sounds support preview, waveform, category/tags, favorite/save, local or OBS
playback intent, approved output-device selection, offline download, report,
share and reviewed assign-to-key. Initial categories: Funny, Gaming, Reaction,
Alert, Transition, Voice, Meme, Horror, Music Sting, Ambient and Community.

Video Memes support upload, thumbnail/preview, duration limits, loop/mute/
volume, fit/aspect/position, monitor selection, OBS playback, collection,
report and reviewed assign-to-key. Playback engines remain separate from the
upload worker and must enforce local resource limits again.
