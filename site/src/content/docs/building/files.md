---
title: "Package your application files"
---

Start with a folder containing the files your application needs to run. Keep build-time source files outside this folder.

## Select files

Use a source directory relative to the build base and specify glob patterns. For example, to copy every application file except debugging symbols:

```yaml
files:
  - source_dir: payload
    include: ["**/*"]
    exclude: ["**/*.pdb", "**/*.map"]
```

The relative paths within your source directory are preserved. For other filtering options see the [files reference](/PolyInstall/reference/files/).

## Choose the output directory

Set build.output_dir relative to the build base. Use build.output_name to include the name, version and target in the output file.

```yaml
build:
  output_dir: dist
  output_name: "{name}-{version}-{target}"
  targets: [windows-x64]
  compression: brotli
```

## Compression

Brotli and GZip trade build time, installation time and download size. Both require temporary space for the ZIP and extracted payload. See the [build reference](/PolyInstall/reference/build/) for supported values and defaults.
