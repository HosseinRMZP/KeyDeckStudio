# `.keydeckpack` format

## Status

This is the security-oriented design contract for Phase 5. **Pack export/import and Community are not implemented in Phase 0/1.** A `.keydeckpack` is untrusted inert data; opening, previewing, or validating it must never execute an action, plugin, script, media file, or network request.

## Container layout

The extension is `.keydeckpack` and the container is ZIP:

```text
manifest.json
profile.json
actions.json
assets/
  icons/
  audio/
  images/
  video/
preview/
  cover.webp
  screenshots/
```

Names are UTF-8, relative, forward-slash paths in canonical form. Duplicate names (including case-insensitive Windows collisions), absolute/drive/UNC paths, `.`/`..` segments, trailing-dot/space aliases, alternate data streams, symlinks, hard links, and reparse points are invalid. Extraction targets a newly created staging directory and every canonical destination must remain beneath it.

## Manifest

Minimum logical fields are:

```json
{
  "schemaVersion": 1,
  "packId": "018fd102-7f2c-7f21-9e86-89d6b1ffca42",
  "packVersion": "1.0.0",
  "name": "Example pack",
  "description": "An inert example",
  "authorId": "publisher-id",
  "license": "SPDX-or-explicit-reference",
  "minimumAppVersion": "1.0.0",
  "maximumAppVersion": null,
  "createdUtc": "2026-07-17T00:00:00Z",
  "updatedUtc": "2026-07-17T00:00:00Z",
  "tags": ["numpad"],
  "requestedPermissions": ["LaunchKnownApplication"],
  "assets": [
    {
      "path": "assets/icons/notepad.webp",
      "mediaType": "image/webp",
      "length": 1234,
      "sha256": "base64url-digest"
    }
  ],
  "contentSha256": "base64url-canonical-content-digest",
  "signature": null,
  "entryProfile": "profile.json"
}
```

Timestamps are UTC ISO 8601. Versions follow a documented SemVer subset. Hashes use SHA-256 over exact uncompressed bytes. The future canonical-content algorithm must define file ordering and manifest signature-field exclusion before signatures ship; an unspecified signature is treated as absent, never as valid.

## Import pipeline

Validation order is intentionally fail-closed:

1. cap compressed archive size before opening;
2. enumerate central-directory entries without extraction;
3. reject encrypted, split, unsupported-compression, duplicate, link, and invalid-path entries;
4. enforce maximum file count, per-file size, total expanded size, and compression-ratio policy while streaming;
5. allowlist expected files/extensions/media types and reject executable/active content;
6. stream each file into isolated staging while hashing and re-checking canonical containment;
7. validate manifest/profile/action schemas and compatible versions;
8. match declared length/hash/content inventory exactly—no undeclared files;
9. calculate permissions from content and require equality with or a safe subset of the declaration;
10. verify signature metadata when supported, then show an inert preview and explicit permission/compatibility warnings;
11. install by an atomic, non-executing move only after confirmation.

Initial importer policy should start conservatively (for example: 256 MiB compressed, 1 GiB expanded, 2,048 files, 256 MiB per file, and a 100:1 ratio), be centrally configurable downward, and be tested at each boundary. These operational limits can tighten without changing the schema and must be shown before rejecting a legitimate large media pack.

## Content and permission policy

Planned permissions are:

- `AudioPlayback`
- `OverlayDisplay`
- `ObsControl`
- `OpenUri`
- `LaunchKnownApplication`
- `KeyboardSimulation`
- `HttpRequest`
- `FileReadFromPack`
- `ShellCommand`
- `PluginExecution`

`ShellCommand` and `PluginExecution` are forbidden for Community packs by default. Executables, DLLs, PowerShell, Batch, JavaScript, native libraries, installers, shortcuts, and files whose content contradicts their declared media type are rejected. `FileReadFromPack` is confined to installed immutable pack assets. A pack cannot read an external path, access a secret, inject keyboard input, launch an unknown process, or contact an arbitrary URL without a locally supported action, calculated permission, preview, and explicit user grant.

Permission grants bind to pack ID, version, canonical content hash, action set, and destination context. An update with changed content requires re-analysis and renewed consent for new or broadened permissions.

## Publishing and signatures

Publisher signatures will provide provenance and tamper evidence, not safety. All structural, hash, schema, compatibility, and permission validation still runs for signed content. Revocation/moderation state is advisory input to install/update decisions and must not make offline local packs uninspectable.
