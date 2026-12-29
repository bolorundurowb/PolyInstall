<div align="center">
  <img
    src="https://raw.githubusercontent.com/bolorundurowb/PolyInstall/refs/heads/master/assets/polyinstall-logo.svg"
    alt="poly install logo"  />
  <h1 align="center">PolyInstall</h1>
</div>

<p align="center">
  <a href="https://github.com/bolorundurowb/PolyInstall/actions/workflows/build-and-test.yml">
    <img src="https://github.com/bolorundurowb/PolyInstall/actions/workflows/build-and-test.yml/badge.svg" alt="Build, Test & Coverage" />
  </a>
  <a href="./LICENSE">
    <img alt="GitHub License" src="https://img.shields.io/github/license/bolorundurowb/polyinstall">
  </a>
  <a href="https://github.com/bolorundurowb/PolyInstall/releases">
    <img alt="GitHub Downloads (all assets, all releases)" src="https://img.shields.io/github/downloads/bolorundurowb/PolyInstall/total">
  </a>
</p>

**Turn your application files into installers for Windows, Linux and macOS with a single YAML manifest.**

PolyInstall is an open-source installer generator for developers who want a convenient way to distribute their
software. Give it a folder containing your application, describe how it should be installed, and build
self-contained installers with a graphical wizard or silent installation.

Package a Go binary, a Python application, a Node.js project, a desktop application, scripts, or any other files
you want to distribute. PolyInstall's CLI and generated installers include their own runtime, so neither packagers
nor end users need to install .NET.

<p align="center">
  <a href="https://github.com/bolorundurowb/PolyInstall/releases">Download PolyInstall</a> ·
  <a href="https://bolorundurowb.github.io/PolyInstall/">Read the documentation</a> ·
  <a href="examples/polyinstall.sample.yaml">Explore the sample manifest</a>
</p>

## Why PolyInstall?

- **One manifest, three platforms.** Keep your packaging configuration in version control, share file rules across
  operating systems, and customise platform-specific tasks.
- **Bring your own application.** Package pre-built binaries, application folders, scripts and assets, regardless of
  the language or framework used to create them.
- **Make installation straightforward.** Offer a branded graphical wizard with a licence agreement, destination
  selection, optional components and installation progress.
- **Automate deployments.** Build dedicated, lightweight silent installers for CI and unattended installation.
- **Integrate with the operating system.** Configure shortcuts, file associations, PATH entries, prerequisite checks,
  environment variables and background services through the manifest.
- **Manage the installation lifecycle.** Support updates, repairs and uninstall. PolyInstall tracks installed files
  so uninstall can preserve unrelated files in the installation directory.
- **Distribute compact installers.** Choose Brotli or GZip compression and optionally sign your releases.

## Build your first installer

### 1. Download PolyInstall

Download the ZIP for your operating system from [GitHub Releases](https://github.com/bolorundurowb/PolyInstall/releases).
Extract it, keeping the CLI and its bundled `stubs/` directory together.

### 2. Describe your application

Place your ready-to-distribute application files in a folder called `payload/` and create a file called
`polyinstall.yaml` alongside it.

```yaml
# yaml-language-server: $schema=https://bolorundurowb.github.io/PolyInstall/schema/v1.json
metadata:
  name: MyApp
  version: 1.0.0
  publisher: My Company

build:
  output_dir: dist
  targets:
    - windows-x64
  compression: brotli

files:
  - source_dir: payload
    include:
      - "**/*"

ui:
  mode: wizard
  theme: system
  wizard_steps:
    - type: welcome
      title: Welcome
    - type: destination
      title: Install location
      default_path: "{LocalAppData}/MyApp"
    - type: progress
      title: Installing
    - type: finish
      title: Complete
```

Change the target to `windows-arm64`, `linux-x64`, `linux-arm64`, or `osx-arm64` to package for those platforms.
You can list multiple targets in the same manifest when you have the corresponding installer stubs and payload
files suitable for each platform. Download additional stubs from the releases page as needed.

### 3. Validate and build

Run these commands from your project's directory, substituting the path to the downloaded CLI as needed.

```bash
polyinstall validate polyinstall.yaml --base .
polyinstall build polyinstall.yaml --base .
```

If the CLI is in your current directory, use `./polyinstall` on Linux and macOS or `.\polyinstall.exe` on Windows.

Your installer will be available in `dist/`. Run it on a machine that matches the target platform to try out the
installation experience.

For more configuration options, see the [complete sample manifest](examples/polyinstall.sample.yaml).

## Choose how to distribute your application

| Platform | Installer formats | System integration |
| --- | --- | --- |
| Windows | EXE | Shortcuts, registry, Windows services, Apps & Features |
| Linux | Self-extracting executable, AppImage | Desktop entries, systemd services, file permissions |
| macOS | Self-extracting executable, DMG | Shortcuts, launchd jobs, file permissions |

AppImage packaging requires a Linux build host with `mksquashfs`. DMG packaging requires macOS with `hdiutil`.
Windows and macOS installers also support optional code signing, with notarization available for macOS DMGs.

Set `build.portable_zip.source_dir` to a publish directory relative to the build base. Use `mode: alongside`
(the default) to emit both an installer and a ZIP, or `mode: only` to produce the ZIP without installer files or
stubs. With multiple targets, include `{target}` in the source directory. For macOS targets, build on macOS and
point the source directory at the signed `.app` bundle, or at a directory that contains exactly one `.app`.
Each ZIP is versioned and listed as `portable-zip` in the build output metadata.

On a macOS build host, set `build.macos.package: dmg` and `build.macos.app_bundle: Release/MyApp.app` with one
macOS target to package a pre-built app directly. The image preserves the app bundle and includes an Applications
shortcut. Installer payload files and stubs are optional in this mode. Existing DMG signing and notarisation
settings apply.

Use a graphical wizard for interactive desktop installation, or set `ui.mode: silent` to produce a smaller installer
without a graphical interface. Wizard installers also accept `--silent` for unattended deployment.
The wizard header prefers the packaged application's logo. Set `ui.logo_path` to override that choice. When no
product branding is available, the header image is hidden.
Welcome, destination, and progress pages wrap long paths. The progress status line and log stay free of internal
payload paths such as `.polyinstall/tools`.
A licence step requires an explicit accept action before setup continues. Silent installs still use `--accept-eula`.
Forward buttons are labelled for the current step, including **I accept**, **Install**, **Update**, **Repair**,
**Finish**, and **Close**.
The destination step rejects an empty folder. If installation fails, Close remains available, and Back is available
when no files have been written.
The wizard shows the current step, hides footer actions that cannot be used, and opens the finish page after a
successful install.
The wizard marks the forward action with the accent style, keeps Cancel quieter, and lets Enter and Escape activate
the default and cancel buttons.

On Windows, PolyInstall can register an uninstaller in Apps & Features. Interactive uninstall asks
`Are you sure you want to remove {product} from this computer?` with Yes/No, and No is the default. Quiet uninstall
(`--quiet`) skips the prompt. On Linux and macOS, use the original installer with `--uninstall --install-dir <absolute-directory>`.

See the [installer comparison](https://bolorundurowb.github.io/PolyInstall/#installer-comparison) for packaging,
customisation and uninstall trade-offs when evaluating PolyInstall alongside other installer generators.

## Build installers in GitHub Actions

Add PolyInstall to your release workflow using the included setup action. It downloads the CLI, verifies the
release checksums and fetches any additional installer stubs you need.

```yaml
- uses: bolorundurowb/PolyInstall/.github/actions/setup-polyinstall@master
  with:
    version: latest
    stub-rids: win-x64 osx-arm64
- run: polyinstall build polyinstall.yaml --base .
```

Run this after your application build has produced the payload files. You can pin a specific PolyInstall version
for consistent builds or use `stub-rids: all` to fetch all available stubs.

## Documentation

- [Documentation and manifest reference](https://bolorundurowb.github.io/PolyInstall/)
- [Example manifest](examples/polyinstall.sample.yaml) with optional features, services and signing examples
- [JSON Schema](schema/v1.json) for editor autocompletion and validation
- [PolyInstall skill](skills/polyinstall/SKILL.md) for AI coding tools that can assist with manifest authoring,
  installer builds and release automation

## Contributing

Contributions, feedback and feature requests are welcome. If you encounter a problem or have an idea for
PolyInstall, [open an issue](https://github.com/bolorundurowb/PolyInstall/issues).

See [CONTRIBUTING.md](CONTRIBUTING.md) to get started with development and
[ARCHITECTURE.md](ARCHITECTURE.md) for an overview of the project internals.

Every pull request that changes the wizard or other installer UI must include screenshots of the
affected screens. Capture those screenshots with the Avalonia headless platform, store them under
[`docs/screenshots/`](docs/screenshots/README.md), and attach them to the pull request.

PolyInstall has been developed with the assistance of generative AI tools. Review and test generated installers
in your target environments before distributing them.

## Licence

See [LICENSE](LICENSE). Third-party notices are available in [THIRD_PARTY_NOTICES.txt](THIRD_PARTY_NOTICES.txt).
