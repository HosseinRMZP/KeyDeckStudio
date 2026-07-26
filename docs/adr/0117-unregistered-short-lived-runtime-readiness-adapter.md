# ADR 0117: Unregistered short-lived runtime readiness adapter

- Status: Accepted for Phase 2D disabled persistence foundation
- Date: 2026-07-27

## Context

The exact schema probe returns safe database state, while the existing
readiness composer consumes short-lived evidence that may also bind exact
opaque protected references. The two boundaries need a reviewed adapter before
any future production composition can be considered.

## Decision

Add an unregistered source that runs the bounded schema probe and creates one
UTC evidence snapshot with a positive lifetime capped at five minutes.
Protected references are accepted only as separately resolved opaque
identifiers, validated at construction, copied exactly and never dereferenced.

Database failure produces generic negative repository and migration flags.
Caller cancellation propagates. The source performs no migration, polling,
logging, reference resolution or background work.

## Consequences

The adapter can be tested with inert persistence and exact reference evidence,
but it is not registered in the host. Production continues to use the
immutable unavailable source, so no account or token capability becomes
available.
