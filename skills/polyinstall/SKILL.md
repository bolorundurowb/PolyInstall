---
name: polyinstall
description: Package applications and other prepared payloads with PolyInstall. Use when authoring or validating PolyInstall manifests, building cross-platform installers, configuring installation features and platform integration, or integrating PolyInstall into release automation.
---

# Package with PolyInstall

PolyInstall generates self-contained installers from a YAML manifest and a folder of files. It can package any application or other payload, regardless of language or framework. The consuming project prepares its own payload. PolyInstall bundles it and handles installation, update, repair and uninstall. Released CLI and installer binaries are self-contained.

## Consult the matching release

- [Documentation and manifest reference](https://bolorundurowb.github.io/PolyInstall/)
- [Release downloads](https://github.com/bolorundurowb/PolyInstall/releases)
- [Sample manifest](https://github.com/bolorundurowb/PolyInstall/blob/master/examples/polyinstall.sample.yaml)
- [Manifest JSON schema](https://bolorundurowb.github.io/PolyInstall/schema/v1.json)

Check `polyinstall --version` and use the schema packaged with that release. When working from a PolyInstall checkout, consult `schema/v1.json`, `examples/polyinstall.sample.yaml` and the semantic validator in `src/PolyInstall.Core.Build/Validation/` for details. The validator also checks relationships and parameters that the schema cannot express.

## Prepare and build

1. Inspect the consuming project's build process, release outputs and supported OS/architecture combinations. Use its existing build commands to stage the actual distributable files, including any dependencies the application itself requires.
2. Use the released CLI archive for the build host. Verify downloads against the release's `SHA256SUMS.txt`. Keep the supplied `schema/` and `stubs/` beside the CLI. Download the matching release's extra stub archives for cross-target builds and extract their RID directories into `stubs/`.
3. Create or update the application's `polyinstall.yaml`. Use a dedicated staging directory for payloads, explicit file rules, a stable product identity across releases, and a version matching the application release.
4. Validate the manifest, build the installers and inspect the resulting files. Test installation, update and uninstall on appropriate target machines or disposable VMs, with the user's authorisation for any machine changes.

Example for a staged payload already suitable for the target platform:

```yaml
# yaml-language-server: $schema=https://bolorundurowb.github.io/PolyInstall/schema/v1.json
metadata:
  name: ExampleApp
  id: com.example.exampleapp
  version: '1.0.0'
  publisher: Example
build:
  output_dir: dist
  compression: brotli
  targets:
    - windows-x64
  windows:
    install_scope: user
    register_arp: true
ui:
  mode: wizard
  wizard_steps:
    - type: welcome
    - type: destination
      default_path: "{LocalAppData}/ExampleApp"
    - type: progress
    - type: finish
files:
  - source_dir: staged-payload
    include:
      - "**/*"
```

With the manifest, staging directory and output directory relative to the project root:

```sh
polyinstall validate polyinstall.yaml --base .
polyinstall build polyinstall.yaml --base . --json
```

- `--base` defaults to the manifest's directory. File sources and output directories resolve against this base. Keep output outside the included payload directories to avoid accidentally bundling previous installers.
- `--stubs <dir>` overrides the default stub directory. `--verbose` provides detailed build diagnostics.
- `build --json` emits structured build results to stdout. `build --output-manifest <file>` writes those results to a JSON file for release automation. Check the exit status and reported artifacts before publishing anything.
- Validation checks the manifest; building also exercises file collection, stubs, packaging and signing. Resolve warnings and errors using the CLI diagnostics.

## Choose platform and installer capabilities

| Manifest target | Stub RID |
| --- | --- |
| windows-x64 | win-x64 |
| windows-arm64 | win-arm64 |
| linux-x64 | linux-x64 |
| linux-arm64 | linux-arm64 |
| osx-x64 | osx-x64 |
| osx-arm64 | osx-arm64 |

Official releases publish CLI archives and stubs for `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, and `osx-arm64`. For `osx-x64`, publish matching stubs yourself.

Each build target uses the collected payload. If application binaries differ by platform or architecture, stage the correct files and use separate manifests or build invocations. Cross-target stubs allow raw installer builds on another host, but native packaging and signing have host-specific requirements.

- Windows produces an EXE. With `build.windows.register_arp: true` (default), the matching Windows uninstall stub is required.
- Linux supports raw installers or `build.linux.package: appimage` (Linux host with `mksquashfs`).
- macOS supports raw installers or `build.macos.package: dmg` (macOS host with `hdiutil`). Set `build.macos.app_bundle` to a relative `.app` directory to package that pre-built app directly into a DMG with one macOS target.
- Optional `build.portable_zip` emits a versioned ZIP from `source_dir`. Use `mode: alongside` or `mode: only`. With multiple targets, include `{target}` in `source_dir`. macOS portable ZIPs require a macOS host and a `.app` bundle, or a directory that contains exactly one `.app`.
- Signing is configured under `build.signing`. Follow the documentation for the platform signing tools and inputs. Use environment variables for credentials and secret paths. macOS notarisation requires DMG packaging.
- `ui.mode: wizard` uses the graphical stub; `ui.mode: silent` uses the smaller UI-less stub.
- `features` declares optional components. Reference their IDs from files, tasks, associations or services as supported. Entries without feature IDs are core.
- `tasks.pre_install`, `tasks.post_install` and uninstall task phases support predefined actions, including prerequisite checks, shortcuts, environment variables, PATH additions and permissions. Consult the manifest reference for the exact parameters and supported phases.
- Use `services` and `file_associations` for their corresponding OS integrations. Gate platform-specific tasks, services and associations with supported `require` predicates such as `os.isWindows`, `os.isLinux`, `os.isMacOS` or `os.isUnix`. These are fixed predicates, with platform-specific capabilities and scope restrictions.
- Use runtime placeholders such as `{AppDir}`, `{LocalAppData}`, `{UserHome}`, `{ProgramFiles}` and `{Desktop}` where supported. Prefer user scope unless the application requires machine-wide installation.

## Automate releases

The GitHub Actions setup action verifies release checksums, installs the CLI and makes it available on PATH. Use the version and extra stub RIDs appropriate to the consuming project. For reproducible builds, pin the desired release and action revision.

```yaml
- uses: bolorundurowb/PolyInstall/.github/actions/setup-polyinstall@master
  with:
    version: latest
    stub-rids: win-x64
- run: polyinstall validate polyinstall.yaml --base .
- run: polyinstall build polyinstall.yaml --base . --output-manifest build-output.json
```

Run these steps after the consuming project's payload build. Upload the generated installers from `build.output_dir` using the existing release workflow.

## Verify installation behaviour

Run the built installer on a matching OS and architecture. A graphical installer also supports `--silent`; the silent stub implies it. Use `--install-dir <absolute-path>`, `--features <comma-separated-ids|all|default>` and `--log <new-absolute-path>` when testing unattended installs. A manifest containing an EULA step requires `--accept-eula` for unattended installation after obtaining consent. `--close-apps` terminates blocking application processes when explicitly intended.

Check the installed payload, requested feature selection, platform integrations and installer exit status. Preserve `.polyinstall/` installation state for updates, repair and uninstall. Test upgrade from an existing version using the same product identity. On Windows with ARP enabled, use the installed `Uninstall.exe` or Add/Remove Programs. On Linux and macOS, use the original installer:

```sh
./installer --uninstall --install-dir /absolute/install/path
```

Use isolated test environments for system services, machine-wide settings and uninstall tests. Verify that unrelated user files survive uninstall. Report the generated artifacts and any target platform behaviour that could not be exercised.
