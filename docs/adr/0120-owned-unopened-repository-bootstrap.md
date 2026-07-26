# ADR 0120: Owned unopened repository bootstrap

- Status: Accepted for Phase 2D disabled persistence foundation
- Date: 2026-07-27

## Context

The protected connection reference, hardened data-source factory and owned
repository composition exist independently. Joining them must not expose the
connection payload, leave a secret buffer alive, open a connection as a side
effect or lose ownership of the provider lifetime.

## Decision

Add an unregistered bootstrap that validates persistence intent before
resolution, resolves only its exact connection reference through the existing
bounded boundary, builds the existing hardened unopened data source and
disposes the temporary secret before returning.

Success returns only the owned repository composition. Failure is one of four
generic categories: invalid intent, unavailable secret, invalid payload or
provider rejection. No connection is opened, no migration runs and diagnostics
carry no reference ID or connection content.

## Consequences

Future composition can own one repository lifetime without handling a raw
connection string. Production does not register or invoke this bootstrap, and
credential provisioning, schema activation and Identity routes remain absent.
