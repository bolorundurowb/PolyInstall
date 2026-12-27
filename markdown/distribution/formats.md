---
title: "Choose a distribution format"
---

Choose the format based on how your users will install or run the application.

| Format | Target | Build host | Guide |
| --- | --- | --- | --- |
| EXE | Windows | Any supported host with matching stub | [Windows installer](/PolyInstall/distribution/windows/) |
| AppImage | Linux | Linux plus mksquashfs | [AppImage](/PolyInstall/distribution/appimage/) |
| DMG | macOS | macOS plus hdiutil | [DMG](/PolyInstall/distribution/dmg/) |
| ZIP | Windows, Linux, macOS | macOS required for macOS ZIP | [Portable ZIP](/PolyInstall/distribution/portable/) |

## Windows ARP

With `register_arp: true` (the default), PolyInstall embeds the uninstall host, copies it to `Uninstall.exe` at the install root, and registers the app in Add/Remove Programs under HKCU or HKLM, including a quiet uninstall command. If registration fails, the copied uninstaller is removed again so no orphaned entry is left.

## Linux AppImage

Set `build.linux.package: appimage`. AppImage creation must run on Linux with `mksquashfs` available on `PATH`. The first PNG in `ui.assets` is used as the AppImage icon.

## macOS DMG

Set `build.macos.package: dmg`. DMG creation requires macOS because PolyInstall invokes `hdiutil`. To package a pre-built app directly, also set `build.macos.app_bundle` to a relative `.app` directory and use one macOS target. That mode skips the installer stub and payload.

## Portable ZIP

Set `build.portable_zip` to emit a versioned ZIP from a publish directory. Use `mode: alongside` or `mode: only`. macOS portable ZIPs require a macOS host and a `.app` bundle.
