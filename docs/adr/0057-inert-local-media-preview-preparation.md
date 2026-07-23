# ADR 0057: Inert local media preview preparation

- Status: Accepted for staged Phase 2B implementation
- Date: 2026-07-23

## Context

Future audio/video browsing needs a preview step, but directly handing a selected or persisted path
to a UI player would bypass the controlled catalogs. Concurrent selections can also let a slower
older resolution overwrite the latest user choice.

## Decision

Add an unregistered `ILocalMediaPreviewSource` that accepts only an opaque reference plus exact
expected media kind. Its filesystem adapter delegates metadata/hash validation to the controlled
audio or video catalog, rebuilds the path only beneath the configured data root, and returns closed
ready, missing, stale or type-mismatch states. It never opens, decodes or plays the file.

Add an Application-layer coordinator that permits one preparation session at a time. A new request
or explicit stop cancels and supersedes the earlier request; generation checks prevent late results
from becoming authoritative. Caller cancellation propagates, malformed ready results fail closed,
and disposal clears the current session. Keep the source and coordinator out of production
dependency injection, UI and IPC in this slice.

## Consequences

- A future preview control can consume only hash-validated controlled paths.
- Selection races and stop/dispose lifecycle are deterministic and cancellation-aware.
- No playback, codec, thumbnail, media handle or process is started by this boundary.
- UI wiring and actual preview playback require a separately reviewed slice.
