# ADR 0011: One active binding per physical key

- Status: Accepted
- Date: 2026-07-19

## Context

The visual editor represents one action or action sequence on each physical key. Earlier persistence behavior could retain separate rows for key-down and key-up on the same scan code. Changing an action to text, which intentionally triggers on key-up, could therefore leave the previous key-down action behind. The editor would reveal that older row after deleting the newer row, making one assignment appear to require several deletions.

## Decision

A selected device may have at most one active binding for a physical key identity, defined by scan code plus extended-key flag. Virtual-key, modifier, lock-state, and transition values remain binding metadata and are not separate physical-key identities.

Saving a binding atomically removes older rows for the same device and physical key before storing the replacement. Deleting a binding removes every legacy duplicate row with that same device and physical-key identity so one user action fully clears the key.

## Consequences

- Reassigning a key replaces its previous action even when the trigger transition changes.
- Existing databases containing historical duplicate rows are repaired when that key is saved or deleted.
- Phase 1 still uses non-exclusive Raw Input; this uniqueness rule does not suppress the key's normal foreground behavior.
