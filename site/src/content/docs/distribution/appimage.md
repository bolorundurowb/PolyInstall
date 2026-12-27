---
title: "Package a Linux AppImage"
---

Build on Linux with mksquashfs available on PATH from the squashfs-tools package.

```yaml
build:
  output_dir: dist
  targets: [linux-x64]
  linux:
    package: appimage
```

Add metadata and files from the [quick start](/PolyInstall/getting-started/quick-start/) manifest. The build produces the raw installer and an AppImage. The first PNG in ui.assets is used as the AppImage icon. Test both outputs on a matching Linux system.
