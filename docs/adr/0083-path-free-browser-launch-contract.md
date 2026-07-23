# ADR 0083: Path-free browser launch contract

- Status: Accepted for staged Phase 2C implementation
- Date: 2026-07-23

## Context

Future exact window discovery needs a trustworthy process receipt. Passing an
executable path mixed with a command string would weaken resource review and
argument safety, while default-browser shell launch may not identify the
process that owns the resulting window.

## Decision

Add a Core request for one exact reviewed plan/step. It carries a caller-owned
launch operation ID, an opaque bounded browser application reference, a
separately normalized credential-free `HTTPS` destination, mandatory
`NewWindow` semantics and a 100 ms through 30 second timeout.

Add an unimplemented Application port returning either an exact
`LaunchedProcessIdentity` (PID plus UTC process-start instant) or one closed
failure status. Failures carry no process identity, executable path, argument
string or platform error detail.

No Windows implementation or runtime registration is added.

## Consequences

- A future adapter must resolve the reviewed resource separately from arguments.
- Window discovery can reject PID reuse after a successful receipt.
- Browser-family flags, profile isolation and process handoff still require a
  separately reviewed adapter design.
