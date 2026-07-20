# Camera effects architecture

## Status

Future design only. `CameraEffectsEnabled` and `SnapCameraKitEnabled` are false.
No camera SDK, virtual-camera Driver, WebView2 package, token or OBS integration
is installed or activated in this revision.

## Provider model

The Application layer defines `ICameraEffectProvider`,
`ICameraEffectSession`, `ICameraInputSource`, and `ICameraOutputSink`. Providers
enumerate typed effect descriptors and create cancellable, asynchronously
disposable sessions between one approved input and output. Sessions must release
camera/GPU/OBS resources on cancellation, device removal, disable and failure.

Planned providers:

- `ObsCameraEffectProvider`: controls allowlisted OBS sources/filters through an
  authenticated, bounded obs-websocket adapter.
- `BuiltInCameraEffectProvider`: future local effects with explicit GPU/CPU and
  privacy limits.
- `SnapCameraKitWebProvider`: isolated research host for Camera Kit Web.
- `VirtualCameraProvider`: future boundary requiring a separate security,
  signing, installation and recovery decision; never incidental.

The first enabled camera milestone is OBS filter control for color correction,
blur, black-and-white, freeze frame, zoom, camera shake, overlay frame and LUT
preset. Effect parameters are typed, bounded and previewed; arbitrary shader,
script and file execution is forbidden.

## Input/output and privacy

Camera permission is requested only at the moment of a user action. Preview is
local by default. No frame is uploaded, persisted or logged unless a separately
described feature obtains explicit consent. Device labels are minimized; raw
frames never enter diagnostics. A visible session indicator and immediate stop
control are required.

OBS sinks validate host, TLS/local policy, authentication, scene/source/filter
identity and reconnect limits. Sensitive streaming/recording changes require
separate confirmation. Failure closes the session and restores a documented
safe state.

## Snap Camera Kit Web research

Camera Kit is treated as a Web integration hosted in a future isolated WebView2
surface, not as a claim of direct native WPF support. Research scope covers
webcam input, lens selection/preview, rendered output and OBS Browser Source
integration. It must measure Windows GPU/CPU behavior and supported Lens
features in the actual Web runtime.

Activation requires a Snap project, staging credentials, privacy/terms UX,
security review and production approval. A production token is not committed or
shipped before Snap review; secrets use deployment secret storage. Staging and
production are distinct. Camera Kit remains off if review, token, browser
isolation, output routing or privacy requirements are incomplete.

Official references:

- Web limitations/performance: https://developers.snap.com/camera-kit/integrate-sdk/web/guides/web-considerations
- App review and production token: https://developers.snap.com/camera-kit/app-review/release-app
