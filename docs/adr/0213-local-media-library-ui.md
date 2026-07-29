# ADR 0213: Expose controlled local media import in the desktop App

- Status: Accepted for the local desktop product
- Date: 2026-07-30
- Depends on: ADRs 0054 and 0055

## Context

The desktop App exposed keyboard automation but not the already reviewed local
audio and video catalogs. Users therefore could not reach the private media
foundation, while account, media and settings navigation expected by the
product direction was absent.

## Decision

Add a desktop media-library page that uses the existing controlled audio and
video catalogs. The user may explicitly select WAV, MP3 or WMA audio and MP4
or WebM video. Existing size, signature, hashing, atomic-copy and opaque-ID
policies remain authoritative. The page shows only committed metadata and
never the selected source path.

Add Account and Settings navigation. Account remains honest Guest Mode and
does not show a fake sign-in control while credential delivery and deployment
remain blocked. Settings exposes the already working language switch and
documents the non-exclusive input and emergency shortcut.

## Consequences

Focused tests prove accepted audio/video metadata appears newest-first and
rejected imports create no visible item. Full integration and localization
parity remain required.

This increment does not yet enumerate prior catalog entries after restart,
edit persisted playlists, upload profile images, activate online sign-in,
publish content or add routes. Those require separate completed increments.
