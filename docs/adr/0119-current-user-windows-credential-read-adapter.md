# ADR 0119: Current-user Windows Credential Manager read adapter

- Status: Accepted for Phase 2D disabled persistence foundation
- Date: 2026-07-27

## Context

The readiness coordinator now accepts a protected-reference resolver, but the
production host still has only a null implementation. The current product is a
per-user Windows application and must not place signing or provider secrets in
files, command lines, logs or source control.

## Decision

Add an unregistered read-only adapter for generic credentials in the current
Windows user's Credential Manager. It accepts only `ManagedSecretStore`
references and maps each validated opaque ID to the fixed
`KeyDeckStudio/` target namespace. Other reference kinds and missing,
empty or oversized values fail closed.

The native credential allocation is freed immediately. Its blob is copied into
the existing owned secret type and the intermediate managed buffer is
cryptographically cleared before return. Caller cancellation is checked before
native access. The adapter never writes, enumerates or deletes credentials and
requires no elevation.

## Consequences

The real read path can be verified against a guaranteed-missing target without
creating a credential. Production registration remains unchanged, so the
adapter is not invoked and Identity remains unavailable. Credential
provisioning and activation require a separate explicit deployment step.
