# ADR 0223: Reviewed Notepad-delay-text sequence

- Status: Accepted for Phase 1
- Date: 2026-08-01
- Amends: ADR 0009 text-position policy

## Context

Phase 1 sequences previously allowed one text action only as the first step.
That prevents generated workflows from launching an arbitrary application and
later typing into an uncertain foreground window, but it also prevents the
common explicit request to open the built-in Notepad and enter reviewed text.

## Decision

Keep first-position text as the general rule and add one exact exception:
three actions consisting of built-in argument-free Notepad, one bounded delay,
and one final explicit text action. Quick Setup emits a fixed 750 ms delay,
previews all three steps and warns the user to retain Notepad focus.

Enforce the same exact structural exception in Core and the IPC validator.
The Agent reconstructs and validates the domain sequence again before
persistence. The final text action never erases the physical trigger character
because it does not run first. Other late text positions, targets, missing
delays, multiple text actions and ambiguous natural-language order remain
rejected.

## Consequences

- One useful multi-step natural-language workflow is available end to end.
- The exception cannot be generalized to arbitrary launch-and-type workflows.
- Foreground focus remains a user-visible limitation; a future target-bound UI
  Automation action would require a separate contract and acceptance review.
