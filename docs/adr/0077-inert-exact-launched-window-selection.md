# ADR 0077: Inert exact launched-window selection

- Status: Accepted for staged Phase 2C implementation
- Date: 2026-07-23

## Context

Window placement must not select an unrelated existing browser window merely
because its executable name matches. Windows process IDs are reusable, multiple
eligible top-level windows may appear, and window titles can contain sensitive
user data.

## Decision

Define an exact launched-process identity from caller-owned launch operation
ID, positive process ID and UTC process start instant. Window candidates expose
only an ephemeral opaque token, exact process identity and bounded eligibility
flags; they contain no title or text.

The pure selector accepts exactly one visible, unowned, non-tool and non-cloaked
candidate with matching PID and start instant. Zero candidates return
`NotFound`; multiple candidates return `Ambiguous`. Both fail closed. Discovery
requests require a timeout from 100 milliseconds through 30 seconds and an
Application port supports cancellation.

This slice adds no native enumeration, launch, placement, UI or runtime
registration.

## Consequences

- PID reuse and unrelated pre-existing windows cannot satisfy exact ownership.
- Ambiguous multi-window launches require a future explicit selection policy.
- Window captions are never collected for matching or diagnostics.
