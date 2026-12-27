---
title: "Package a macOS DMG"
---

On macOS, build a DMG with hdiutil. You can package an installer or distribute a pre-built application bundle directly.

## Direct application bundle

Use a single macOS target. Place your application at Release/MacApp.app, then download the [complete manifest](/PolyInstall/examples/macos-dmg.yaml).

```yaml
build:
  output_dir: dist
  targets: [osx-arm64]
  macos:
    package: dmg
    app_bundle: Release/MacApp.app
```

This mode preserves the app bundle, includes an Applications shortcut and does not require installer stubs. Test the DMG on macOS. Review [signing and notarisation](/PolyInstall/distribution/signing/) before distributing.
