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

**PolyInstall** is a manifest-driven installer generator. Package your applications into cross-platform,
self-extracting binaries from a single YAML file, with a modern Avalonia-based installation UI for Windows, Linux,
and macOS.

> This project was developed with the help of **generative AI** tools.
> Treat the code, manifests, and documentation accordingly: verify behaviour, review changes before you rely on them in
> production, and apply your own judgement and testing.

## Documentation

For detailed guides, manifest reference, examples, CLI options, and troubleshooting, see the
**[PolyInstall documentation](https://bolorundurowb.github.io/PolyInstall/)**.

AI coding tools can use the [PolyInstall skill](skills/polyinstall/SKILL.md) for manifest authoring,
installer builds, and release automation. Copy the `skills/polyinstall/` folder into your tool’s
skills directory, or point the tool to its `SKILL.md`.

## Key features

- **YAML manifests** — metadata, files, build targets, UI, services, and tasks in one file
- **Prerequisite checks** — check for a command on PATH or a file, warn in the log and on the finish page, or opt into stopping before files are copied.
- **Managed environment variables** — set user variables on Windows, Linux and macOS, and machine variables on Windows and Linux. Updates clean up settings they still own when a task is removed. Uninstall also performs this cleanup. On Linux and macOS, run the original installer with `--uninstall --install-dir <absolute-directory>`.
- **Cross-platform installers** — Windows (.exe), Linux (AppImage), and macOS (DMG)
- **Compact payloads** — Brotli and GZip compress the entire ZIP in one pass to reduce download size. Installation can require more temporary disk space for the unpacked ZIP.
- **Service registration** — Windows services, Linux systemd units, and macOS launchd jobs
- **Avalonia UI** — responsive installer wizard across desktop platforms
- **Windows uninstall** — removes recorded payload files and preserves other files in the install directory

## How PolyInstall compares

**PolyInstall is designed for projects that target more than one OS.** Use one YAML manifest for any combination of
Windows, Linux and macOS. Share file rules and optional features, tailor shortcuts and services per OS, and build
self-contained installers with a wizard or in silent mode.

- **InstallShield** suits Windows deployments that require MSI, MSIX, MSP patches or prerequisite chaining.
  PolyInstall ships a Windows EXE and can check for prerequisites.
- **NSIS** suits Windows installers that need very low overhead or custom logic through scripts and plug-ins.
  PolyInstall's bundled runtime adds more download overhead, especially with the wizard, and customisation uses
  predefined manifest tasks and wizard steps.

See the [full installer comparison](https://bolorundurowb.github.io/PolyInstall/#installer-comparison) for platform
packaging and uninstall trade-offs.

## Quick start

1. Download the `polyinstall` zip for your host OS from
   **[GitHub Releases](https://github.com/bolorundurowb/PolyInstall/releases)** and extract it (`polyinstall` and
   `stubs/` should sit in the same folder).

2. Author a manifest — start from [`examples/polyinstall.sample.yaml`](examples/polyinstall.sample.yaml) and set
   `metadata`, `files`, and `build.targets`.

3. Build your installer:

   ```bash
   ./polyinstall build /path/to/your.manifest.yaml --base /path/to/payload-root
   ```

   On Windows, run `polyinstall.exe` instead of `./polyinstall`.

4. Run the produced installer on a machine that matches the target you built.

Built files land under `build.output_dir` from the manifest (relative to `--base`). For CI integration, signing,
manifest schema, and building from source, see the [documentation](https://bolorundurowb.github.io/PolyInstall/).
On macOS, the CLI signs and verifies the complete installer when `build.signing.macos` is configured. Use a
single-architecture arm64 or x64 stub for each target.

### GitHub Actions

The `setup-polyinstall` action downloads a release, verifies its checksums, and puts `polyinstall` on `PATH`. The CLI
zip only carries stubs for the runner's own platform; list any other targets in `stub-rids` so one runner can build
installers for all of them:

```yaml
- uses: bolorundurowb/PolyInstall/.github/actions/setup-polyinstall@master
  with:
    version: latest          # or v2.3.0
    stub-rids: win-x64 osx-arm64   # or "all"
- run: polyinstall build polyinstall.yaml --base .
```

Outputs: `polyinstall-path`, `install-dir`, `stubs-dir`, `version`, and `rid`.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) for development setup and pull request guidance.

## License

See [LICENSE](LICENSE). Third-party notices are in [THIRD_PARTY_NOTICES.txt](THIRD_PARTY_NOTICES.txt).
