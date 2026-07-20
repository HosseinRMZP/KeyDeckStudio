# ADR 0017: Snap Camera Kit remains isolated Web research

- Status: Research only
- Date: 2026-07-20

## Context

Camera Kit documents a Web SDK with browser-specific performance and Lens
limitations. This does not establish direct native WPF support.

## Decision

Research a future `SnapCameraKitWebProvider` inside an isolated WebView2/Web
surface, including webcam input, lens preview, rendered output and OBS Browser
Source routing. Keep `SnapCameraKitEnabled` false. Install no SDK and commit no
token. Production requires Snap app review and a production token supplied by
deployment secret storage.

## Consequences

Research must measure actual Web/Windows performance and privacy behavior.
Failure to obtain approval, secure isolation or safe output keeps it disabled.
