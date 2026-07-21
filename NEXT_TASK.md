# Next task

## Objective

Add disabled server-owned bounded media-metadata facts after successful
quarantine inspection, without integrating a decoder or reading media bytes.

## First scope

- Define versioned metadata facts bound to the exact accepted inspection state.
- Apply separate bounded duration/stream/dimension policies for SoundClip and
  VideoMeme using the existing media taxonomy.
- Require deterministic exact replay and fail closed on mismatch, stale facts,
  impossible values or conflicting replay.
- Add pure validation/transitions and focused tests; no production repository.

## Acceptance criteria

- Client-authored commands cannot claim extracted duration, stream or dimensions.
- Audio rejects video dimensions; video requires bounded positive dimensions;
  all media has bounded duration and stream counts.
- No file read/write, metadata extraction, decoder, FFmpeg, worker, route,
  database, network operation, object-store call or UI exists.
- Release Build succeeds and all current tests pass.

## Explicitly out of scope

- Actual extraction, decoding, transcoding, moderation or publication.
- PostgreSQL, deployment, social features, Camera Kit, cloud sync, Driver,
  elevation or system installation.
