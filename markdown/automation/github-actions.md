---
title: "Build installers in CI"
---

Use GitHub Actions to validate manifests on pull requests and build release installers from the same YAML file you use locally. The project includes a reusable setup action that downloads a PolyInstall release, verifies its checksum, extracts it, and adds `polyinstall` to `PATH`.

**Choose a runner that matches the output you need** The release CLI archive includes the stub for its own RID. A Linux runner is the easiest path for `linux-x64` output and AppImage packaging, a Windows runner for `windows-x64`, and a macOS ARM64 runner for `osx-arm64`, DMG packaging, and macOS portable ZIPs. Cross-target raw installer builds are possible when you also provide the matching `stubs-<rid>` archive or custom stubs directory.

**Public release downloads** Keep `github-token: ""` when downloading the public PolyInstall release from another repository. Set a token only when you point the action at a private release repository or mirror, or when you hit GitHub API rate limits resolving `version: latest`.

## Setup action reference

`bolorundurowb/PolyInstall/.github/actions/setup-polyinstall` downloads the CLI zip for the runner, verifies it against the release's `SHA256SUMS.txt`, extracts it, adds the CLI folder to `PATH`, and prints `polyinstall --version`. Because the CLI zip includes the wizard, silent, and (on Windows) uninstall stubs for its RID, no extra steps are needed for same-OS builds.

| Input | Default | Purpose |
| --- | --- | --- |
| `version` | `latest` | `latest`, `vX.Y.Z`, or `X.Y.Z`. Pin a version for reproducible builds. |
| `rid` | From the runner | `win-x64`, `linux-x64`, or `osx-arm64`. Inferred for Windows X64, Linux X64, and macOS ARM64 runners; set explicitly elsewhere. |
| `install-dir` | `$RUNNER_TEMP/polyinstall` | Where the release zip is extracted. |
| `github-token` | empty | Token for private release repositories or higher API rate limits. |
| `repository` | `bolorundurowb/PolyInstall` | Repository that owns the releases, for forks and mirrors. |
| `asset-dir` | empty | Local folder holding a release zip and `SHA256SUMS.txt`, for offline mirrors and tests. Requires a concrete `version`. |

| Output | Value |
| --- | --- |
| `polyinstall-path` | Full path to the installed `polyinstall` executable. |
| `install-dir` | Directory containing the extracted release. |
| `version` | The resolved release tag, for example `v2.3.0`. |
| `rid` | The resolved runtime identifier. |

## Validate manifests on pull requests

A lightweight validation workflow catches schema mistakes, missing payload paths, invalid shortcut parameters, and incompatible task/platform settings before a release job tries to package artifacts.

```yaml
name: Validate installer manifest

on:
  pull_request:
    paths:
      - "installer/**"
      - ".github/workflows/installer.yml"

jobs:
  validate:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4

      - uses: bolorundurowb/PolyInstall/.github/actions/setup-polyinstall@v2.3.0
        with:
          version: v2.3.0
          github-token: ""

      - name: Validate manifest
        run: polyinstall validate installer/manifest.yaml --base installer
```

## Build and upload installers

Use a matrix when you want separate artifacts per target. The example below sets `APP_VERSION` from the tag name so manifests can use `${APP_VERSION:-0.0.0-local}` without hard-coding release versions. For per-target matrix builds, set `build.targets` in the manifest to a substituted value such as `"${POLYINSTALL_TARGET:-windows-x64}"`.

```yaml
name: Build installers

on:
  push:
    tags:
      - "v*"
  workflow_dispatch:

jobs:
  build:
    strategy:
      fail-fast: false
      matrix:
        include:
          - runner: windows-latest
            rid: win-x64
            target: windows-x64
            artifact: installer-windows-x64
          - runner: ubuntu-latest
            rid: linux-x64
            target: linux-x64
            artifact: installer-linux-x64
          - runner: macos-14
            rid: osx-arm64
            target: osx-arm64
            artifact: installer-osx-arm64

    runs-on: ${{ matrix.runner }}
    steps:
      - uses: actions/checkout@v4

      - uses: bolorundurowb/PolyInstall/.github/actions/setup-polyinstall@v2.3.0
        with:
          version: v2.3.0
          rid: ${{ matrix.rid }}
          github-token: ""

      - name: Validate manifest
        env:
          POLYINSTALL_TARGET: ${{ matrix.target }}
        run: polyinstall validate installer/manifest.yaml --base installer

      - name: Build installer
        env:
          APP_VERSION: ${{ github.ref_name }}
          POLYINSTALL_TARGET: ${{ matrix.target }}
        run: polyinstall build installer/manifest.yaml --base installer

      - name: Upload installer artifacts
        uses: actions/upload-artifact@v4
        with:
          name: ${{ matrix.artifact }}
          path: installer/dist/**
```

## Smoke-test the installer you just built

Silent mode makes it straightforward to install the artifact on the runner and assert on the result. Use `--json` to find the artifact path without guessing file names.

```yaml
      - name: Build and install silently (Linux)
        if: runner.os == 'Linux'
        shell: bash
        run: |
          set -euo pipefail
          polyinstall build installer/manifest.yaml --base installer --json > build.json
          installer=$(jq -r '.artifacts[] | select(.type == "installer" and .target == "linux-x64") | .path' build.json)
          chmod +x "$installer"
          "$installer" --silent --install-dir "$RUNNER_TEMP/app" --features all \
            --log "$RUNNER_TEMP/install.log"
          test -f "$RUNNER_TEMP/app/.polyinstall/install-state.json"
```

## Use secrets carefully

Store signing passwords and keychain material in GitHub secrets, then reference them through environment variables such as `WINDOWS_CERT_PASSWORD`. Do not substitute runtime secrets into the manifest because the resolved manifest is embedded in the installer.

## Keep output predictable

Set `build.output_name` to a template such as `{name}-{version}-{target}` so artifact upload patterns and release automation do not depend on display-name formatting.
