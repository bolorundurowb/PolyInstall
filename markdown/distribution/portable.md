---
title: "Build a portable ZIP"
---

Distribute files for users who prefer to extract and run an application directly. Set build.portable_zip.source_dir relative to the build base.

```yaml
build:
  output_dir: dist
  targets: [windows-x64]
  portable_zip:
    source_dir: payload
    mode: only
```

Use mode: alongside to produce both the installer and a portable ZIP, or mode: only for ZIP-only output. With multiple targets use {target} in the source directory. For macOS targets, build on macOS and supply a signed .app bundle or a directory containing exactly one .app.

[Download the ZIP-only example](/PolyInstall/examples/portable.yaml). After building, inspect the resulting versioned ZIP in dist/.
