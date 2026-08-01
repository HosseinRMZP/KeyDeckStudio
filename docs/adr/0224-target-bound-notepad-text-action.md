# ADR 0224: Target-bound Notepad text action

- Status: Accepted for Phase 1
- Date: 2026-08-01
- Supersedes: ADR 0223 for newly authored Notepad-text requests

## Context

The reviewed Notepad-delay-text sequence is useful and passed one real
selected-keyboard acceptance check, but its final `SendInput` text step still
depends on Notepad retaining foreground focus. A user changing focus during the
fixed delay can send approved text to the wrong application.

## Decision

Add `WriteNotepadTextAction` as a separately typed root action. It contains only
one explicit, single-line value under the existing 500 UTF-16-character bound.
It cannot be nested in a sequence and cannot select an executable, arguments,
an existing window or an arbitrary UI Automation target.

The Windows implementation starts the exact built-in `System32\notepad.exe`
without arguments and retains ownership of that process. It polls for at most
five seconds for a writable Document/Edit control, requires both the top-level
window and editable control to report the exact started process ID, and writes
through UI Automation `ValuePattern`. It does not activate the window or use
foreground `SendInput`. Cancellation, readiness timeout, an unavailable or
read-only control, process exit and provider failure return closed outcomes.
If the owned operation does not complete within its outer bound, or otherwise
fails after launch, only that newly created Notepad process is terminated so a
late write cannot occur.

Advance local IPC to version 11 on the isolated `Agent.v11` pipe. Add the exact
`NotepadText` action and `SaveNotepadTextBinding` request, storing the reviewed
value under the additive `notepad-text-v1:` persistence prefix. Existing
version-1 binding rows and the legacy reviewed sequence remain readable and
executable. Quick Setup now authors the target-bound action for the explicit
ordered Notepad-then-text request.

## Consequences

- Changing foreground focus cannot redirect newly authored Notepad text.
- The capability remains specific to a fresh built-in Notepad process; it is
  not general visual computer control or arbitrary application automation.
- IPC peers must both use protocol version 11; the versioned pipe prevents
  accidental communication with older peers.
- Real Windows Notepad UI Automation still requires one manual selected-key
  acceptance check, including deliberately changing foreground focus.
