# ADR 0074: App-level hidden approval binding audit

- Status: Accepted for staged Phase 2B implementation
- Date: 2026-07-23

## Context

Compiled XAML alone does not prove that the production gate collapses the
Composer approval surface or that an explicitly enabled host binds the intended
command. Localization parity also needs regression coverage as new closed
states are added.

## Decision

Add a focused STA WPF integration test that loads the real App resources and
`SmartActionLabView`. It verifies the production preview is collapsed, a test
host with both gates enabled exposes the preview and approval panel, the
confirmation button references the tested approval command, and all
English/Persian resource keys remain in parity with non-empty approval text.

The test does not launch the Agent, click the command, enable production flags,
inject input or play media.

## Consequences

- Gate and binding regressions fail before manual UI testing.
- The test uses one WPF `Application` instance on a dedicated STA thread.
- Runtime enablement remains outside the approved Phase 2A/2B scope.
