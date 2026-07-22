# ADR 0047: Reviewed HTTPS website action

- Status: Accepted
- Date: 2026-07-23

## Context

The first post-Phase-1 action-library extension lets a user assign a website to
one physical key. Treating arbitrary text as a shell command or fetching a URL
inside the Agent would widen the execution and network trust boundaries.

## Decision

Add one explicit `OpenWebsiteAction` containing a normalized absolute `HTTPS`
URL of at most 2,048 characters. Reject credentials, control characters,
missing/invalid hosts, non-HTTPS schemes, and unrelated action payloads at the
App, IPC, Agent, persistence-load, and launcher boundaries.

The launcher passes the reviewed URL as the `FileName` of a typed
`ProcessStartInfo` with `UseShellExecute=true`, allowing Windows to open the
default browser. KeyDeck Studio performs no DNS lookup, HTTP request, redirect,
download, or browser automation. The URL remains data and is never concatenated
into a command, argument string, PowerShell, or script.

Persist root website actions using the versioned inert `website-v1:` prefix in
the existing bounded action column. Website steps are not added to sequences in
this slice. The App-Agent wire protocol advances from version 7 to version 8;
the pipe name changes with it so mismatched processes fail closed.

## Consequences

- Users can review and assign a website without granting the Agent an HTTP
  client or arbitrary command capability.
- The default browser owns navigation, redirects, downloads, authentication,
  and its own security policy after launch.
- Existing version-7 App/Agent processes cannot communicate with version 8 and
  must be updated together.
- Broader URL actions, webhooks, embedded browsers, and sequence website steps
  require separate review.
