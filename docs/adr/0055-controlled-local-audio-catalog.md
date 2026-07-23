# ADR 0055: Controlled local audio catalog

- Status: Accepted for staged Phase 2B implementation
- Date: 2026-07-23

## Context

Approved automation plans refer to audio through opaque IDs, but the compiler had no trusted
resolver. Passing a user-selected path directly into a plan would allow provider or persisted data
to bypass the existing audio-path review boundary. Imported files and sidecar metadata also remain
untrusted after they enter the per-user data root.

## Decision

Add an unregistered local audio catalog that accepts only an explicitly selected, fully qualified
local WAV, MP3 or WMA path. Reject UNC paths, unsupported extensions, files larger than 64 MiB and
files whose bounded header does not match the declared format. Copy accepted bytes through a
cancellation-aware bounded stream into a temporary directory under the configured data root,
calculate SHA-256 during the copy, write strict versioned metadata, then atomically rename the
directory to an opaque `aud_` identifier. Never persist the source path or provider prompt.

Every read revalidates the opaque identifier, strict bounded metadata, exact size and content hash.
The audio implementation of `IAutomationResourceResolver` returns stale, missing and type-mismatch
states without exposing an unvalidated path. The catalog remains outside dependency injection,
IPC, UI and playback until a later vertical slice explicitly wires those boundaries.

## Consequences

- Approved audio plans can compile against controlled copied bytes without trusting a source path.
- Cancellation and failed imports do not commit partial assets.
- A local modification is detected before the resolver supplies a path.
- The initial catalog has no delete, rename, playlist, duration extraction, preview or playback UI.
- Video requires a separate bounded format policy and catalog extension.
