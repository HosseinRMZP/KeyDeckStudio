# ADR 0219: Quick Setup local authoring surface

- Status: Accepted for Phase 1
- Date: 2026-07-30

## Context

The existing Smart Action Lab can already turn a bounded Persian or English
request into one reviewed Phase 1 action and save it to the selected physical
key. Its user flow still requires visiting Keyboard Designer to capture a key,
and its experimental naming hides that the supported path is usable now.

The broader product direction is an offline Windows assistant that converts a
request into a reviewed typed plan and assigns it to a keyboard key. Arbitrary
computer control and generated code are not safe Phase 1 capabilities.

## Decision

Present the existing surface as Quick Setup and place the existing bounded key
capture command beside its selected-key status. The user selects a physical
keyboard once, starts capture from Quick Setup, presses the target key, writes
the request, reviews the deterministic proposal and saves it through the
existing allowlisted binding path.

This change adds no new action kind, planner authority, persistence or wire
format. It does not enable the Phase 2 Automation Composer gates, generated
code, shell commands, visual computer control, Driver behavior or online
service. Unsupported requests continue to fail closed.

## Consequences

- The complete supported authoring loop is available from one page.
- The UI describes current behavior honestly as an offline assistant.
- Future typed actions can extend the same reviewed flow without allowing
  provider output to execute directly.
