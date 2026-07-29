# ADR 0183: Protected authenticated Google callback request bootstrap

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29

## Context

The final owned authenticated callback request composition still required its
callback flow, repository, signing key and refresh-hash key lifetimes to be
joined manually. The existing three-reference authenticated sign-in bootstrap
already enforced the persistence and key bounds and cleanup rules.

## Decision

Add an internal bootstrap that accepts ownership of one callback flow and
delegates connection, signing-key and refresh-hash-key resolution to the
existing authenticated sign-in bootstrap. The successful bootstrap result
also carries a borrowed repository port captured before ownership transfer.
That port remains lifetime-bound to the returned sign-in composition and is
used only to construct the external create-or-link coordinator.

On success, callback flow, repository, both keys and authenticated sign-in are
transferred into the final request composition. Failure, validation exception
or cancellation disposes the transferred callback flow and relies on the
existing bootstrap to release every partial protected secret, key, repository
and data-source handle.

## Consequences

Seven generated-payload and fake-callback cases cover exact resolution order,
closed completion without a connection, missing connection, invalid refresh
key, reference distinctness, cancellation, full ownership and redacted
diagnostics. A regression assertion proves the borrowed repository port closes
with its owning sign-in composition.

No ASP.NET host wiring, route, runtime registration, response serialization,
real authentication, network request or UI is added.
