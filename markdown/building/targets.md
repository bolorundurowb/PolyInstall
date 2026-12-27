---
title: "Build for multiple platforms"
---

Choose targets that match your application binaries. The CLI combines each target with its matching stub. The release includes stubs for the host platform, and additional stubs are available from the release page.

## Target identifiers

Most users only need the manifest target tokens. The .NET runtime identifiers matter when you publish your own stubs, extract separate release stub archives, or set `build.stub_path`.

| Manifest token | Stub folder |
| --- | --- |
| `windows-x64` | `win-x64` |
| `windows-arm64` | `win-arm64` |
| `linux-x64` | `linux-x64` |
| `linux-arm64` | `linux-arm64` |
| `osx-x64` | `osx-x64` |
| `osx-arm64` | `osx-arm64` |

