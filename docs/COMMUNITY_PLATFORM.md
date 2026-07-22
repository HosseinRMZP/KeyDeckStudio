# Community platform architecture

## Status and boundary

This is a future architecture contract, not an implemented service or visible
feature. Guest users keep all current local automation. Every Community flag is
disabled by default; no placeholder control may imply otherwise.

KeyDeck Studio's product direction combines visual keyboard automation with a
streamer media library, user-generated-content platform, soundboard/video/camera
libraries, marketplace-style discovery, and creator social network.

## Profile separation

- `AutomationProfile` is local automation state: devices, physical keys,
  bindings, layers, and action references. It belongs to the desktop domain.
- `CreatorProfile` is account/social state: public identity, biography, content,
  collections, followers, and visibility. It belongs to the Community domain.

The unqualified word `Profile` is forbidden in new domain contracts. Existing UI
text may be corrected incrementally without a broad Phase 1 refactor. Neither ID
is interchangeable with the other.

## Account and social entities

`UserAccount`, `ExternalIdentity`, `CreatorProfile`, `UserSession`,
`RefreshTokenRecord`, `UserRole`, `UserBlock`, `UserFollow`, `UserNotification`,
and `UserPreference` are server-owned entities with opaque IDs and UTC audit
timestamps. `CreatorProfile` contains username, display name, avatar/banner
asset references, bio, bounded social links, optional country, preferred
language, visibility, denormalized follower/following/upload counters, and
created/updated timestamps. Counters are projections, not authorization facts.

Following, comments, and notifications are deferred to Community Phase G.
Blocking must affect discovery, feeds, comments, notifications, and direct
profile visibility consistently before social features ship.

The disabled Phase A foundation now keeps the original `CreatorProfile`
constructor unchanged and adds separate versioned asset-reference, projected
counter and optimistic-revision records. Avatar and banner values are opaque
future media IDs, never paths or URLs. Create/update commands contain no
counter fields; exact lowercase normalized usernames are reserved atomically.
The only repository implementation is a thread-safe test fake proving username
uniqueness, revision conflicts, cancellation and rollback.

Creator Profile reads now have a pure authorization policy. Accounts must be
enabled for every read; an active owner may read a private profile, while any
public projection additionally requires Community to be enabled and the profile
to be public. Suspended, deleting and deleted accounts fail closed. Public
projections omit account ownership and internal revision, bind the decision to
the exact profile revision, and disclose country/social links only when their
explicit preferences allow it.

Disclosure preferences are separate server-owned state with optimistic
revisions and UTC timestamps. Only the authenticated owner may create or update
them through the atomic repository boundary. Missing state disables both
optional categories; anonymous and non-owner writes make no mutation. The only
repository implementation remains a test fake, with no UI or Community route.

## Media and collections

`MediaAsset` is the shared metadata root for `SoundClip`, `VideoMeme`,
`ImageMeme`, `CameraEffect`, `ObsPreset`, `OverlayPreset`, `ActionPack`, and
`IconPack`. Its versioned contract includes owner, type, title/description,
tags/category, visibility, moderation/copyright/license/source declarations,
bounded media dimensions/duration/size/MIME fields, hashes and derived-asset
references, counters, and UTC lifecycle timestamps.

Visibility is `Private`, `Unlisted`, `Public`, or `Removed`. Moderation is an
independent state: `Pending`, `Processing`, `Approved`, `Rejected`,
`Quarantined`, or `Removed`. Public visibility never bypasses moderation.

`Collection`, `CollectionItem`, `CollectionCollaborator`, and
`CollectionFollower` support `Soundboard`, `VideoPlaylist`,
`CameraEffectCollection`, `MixedCollection`, `FavoriteCollection`, and
`CreatorPack`. A collection has an owner, name, description, cover asset,
visibility, ordered items, tags, item/follower projections, and timestamps.
Saving another creator's collection creates a reference, not ownership.

The first disabled Phase C contract is narrower: an authenticated exact owner
may save a `Private` Soundboard draft containing one to 64 unique opaque
`SoundClip` references in explicit contiguous order. Text is bounded, trimmed
and NFC-normalized; optimistic revision and exact replay are deterministic and
mutable item inputs are copied. A new mutation requires a complete copied
server snapshot proving each exact asset revision is an owner-matched,
`Private/Pending` processed `SoundClip`; client type claims alone are rejected.
This provides no playback, sharing, publication, route, database, network,
storage or UI behavior.

An owner-only detail projection binds authorization to the exact private
Soundboard revision and rechecks current server snapshots. Items expose only an
opaque ID, order and `Available`/`Unavailable`; current owner/type/revision and
Private/Pending state must all match for availability. Internal evidence and
delivery authority are never projected.

Private Soundboards also have a reversible optimistic Active/Archived lifecycle.
Only the exact owner may archive or restore; both operations advance the shared
collection revision and require forward UTC time. Archived drafts cannot be
edited or projected as details, while all SoundClip references remain intact.

The owner index accepts at most 100 validated drafts for one authenticated exact
owner, snapshots input, rejects duplicate IDs and sorts newest first with a
stable ID tie-breaker. Entries expose only collection ID, name, lifecycle and
update time so archived drafts can be selected for restore without media data.

This disabled Phase C Soundboard contract slice is closed and summarized in
`PHASE_C_SOUNDBOARD_STATUS.md`. Cross-contract verification keeps every future
feature flag disabled and confirms that App/Agent contain no Identity reference
or Soundboard runtime path.

Adding a collection to an `AutomationProfile` creates reviewed local action
references. Missing local files, executables, devices, and secrets become
`UnresolvedLocalReference` values and never silently map to another target.

## Product surfaces

Future navigation: Discover, Sounds, Video Memes, Camera Effects, Action Packs,
Playlists, Creators, Following, Saved, and Uploads. Discover may expose Trending,
New, Most Used, Staff Picks, Categories, Recommended, and Following Feed only
after ranking/privacy/moderation rules exist.

Future screens: Sign In, Create Account, Creator Profile, Edit Creator Profile,
Discover, Sounds, Video Memes, Camera Effects, Playlists, Saved Content, Upload
Studio, Moderation Status, Notifications, Copyright Center, and Account and
Privacy. Content cards show preview, title, creator, duration, category, Like,
Save, Assign to Key, More, and moderation/license badges. Disabled flags keep
these routes absent rather than dead.

## Service boundaries

Planned logical projects are `KeyDeckStudio.Identity`, `.Community`, `.Media`,
`.CameraEffects`, `.Moderation`, `.Storage`, and `.BackgroundJobs`, with
deployables `KeyDeckStudio.Community.Api` and `KeyDeckStudio.Media.Worker`.
They are boundaries, not scaffolds in this revision. The API owns identity,
metadata and policy; object storage owns bytes; workers own scanning,
transcoding and derived assets; the desktop remains an untrusted public client.

## Feature flags and phases

The code catalog defines `AccountsEnabled`, `CommunityEnabled`,
`UploadsEnabled`, `SocialFeaturesEnabled`, `CameraEffectsEnabled`,
`SnapCameraKitEnabled`, `CopyrightReportingEnabled`, and `CloudSyncEnabled`.
Every default is `false`, including Accounts, because only its architecture is
recorded here.

Community phases are: A Authentication/Creator Profile; B media metadata,
pipeline and private uploads; C Sounds/collections; D video/overlay; E OBS and
built-in camera effects; F public publication/search/discovery; G social
interactions/notifications; H isolated Snap Camera Kit Web research.

Phase A contracts now share a fail-closed capability matrix across
authentication, sessions, Creator Profile, disclosure, deletion and export.
Accounts and Community defaults remain false; this matrix enables no route or
runtime behavior.
