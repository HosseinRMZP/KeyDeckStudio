# ADR 0056: Controlled local video catalog

- Status: Accepted for staged Phase 2B implementation
- Date: 2026-07-23

## Context

The local-audio slice established controlled copied storage, but short local video assets require
their own size and container policy. Merely accepting a video extension would allow unrelated or
renamed files into future preview and playback boundaries.

## Decision

Add a separate unregistered `ILocalVideoCatalog` and filesystem adapter for explicitly selected
local MP4 and WebM files. Reject UNC and non-qualified paths, unsupported extensions, files larger
than 256 MiB, MP4 files without an ISO base-media `ftyp` signature, and WebM files without both the
EBML header and bounded `webm` document marker. Stream accepted bytes into a temporary directory
under the configured data root while calculating SHA-256, write strict versioned metadata, and
atomically commit them behind an opaque `vid_` identifier.

Every catalog read revalidates the identifier, metadata, exact byte length and content hash. Keep
video separate from `IAutomationResourceResolver` until a reviewed video action and execution
boundary exist. Do not register the catalog in dependency injection, IPC or UI in this slice.

## Consequences

- Local video bytes can be admitted without trusting their selected source path after import.
- Cancellation and validation failure do not create a committed catalog item.
- Mutation after import fails closed on the next catalog read.
- Duration, dimensions, codecs, thumbnails, preview and playback remain deferred.
