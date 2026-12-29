# PolyInstall architecture

This document describes how PolyInstall is structured: projects, data flow, bundle format, and runtime behaviour. For day-to-day contributor workflow (build, test, PRs), see [CONTRIBUTING.md](CONTRIBUTING.md). For end-user usage, see the [documentation site](https://bolorundurowb.github.io/PolyInstall/).

## Overview

PolyInstall separates **build time** from **run time**:

1. **Build time** — The `polyinstall` CLI reads a YAML manifest, validates it, globs application files, compresses them into a zip payload, and **appends** manifest + payload to a pre-published **stub** executable (`PolyInstall.Runtime`). The output is a self-extracting installer binary per `build.targets` entry.

2. **Run time** — The stub reads the appended bundle from its own executable path, decompresses the payload to a temp directory, shows an Avalonia wizard (`PolyInstall.UI`), copies files to the chosen install directory, runs tasks (shortcuts, registry, services, etc.), and writes install metadata under `.polyinstall/`.

On Windows, when Add/Remove Programs registration is enabled, the CLI also embeds a trimmed **`PolyInstall.Uninstall`** host in the payload. After install it is copied to `Uninstall.exe` at the install root for ARP and command-line uninstall.

```
┌─────────────────┐     YAML manifest + payload files
│  polyinstall    │
│  CLI            │──── glob → zip → compress → append to stub
└────────┬────────┘
         │
         ▼
┌─────────────────┐     User runs installer
│ PolyInstall.    │──── read footer → decompress → extract → wizard
│ Runtime (stub)  │──── InstallCoordinator → tasks / services / state
└─────────────────┘
```

## Solution layout

Solution file: `src/PolyInstall.slnx`.

| Project | Role |
|---------|------|
| **`PolyInstall.Core`** | Shared manifest models, bundle read/write, install/uninstall coordinators, task engine, platform abstraction (PAL), conditions, path placeholders. No YAML or Avalonia dependencies. |
| **`PolyInstall.Core.Build`** | Build-only utilities: YAML parsing (`YamlDotNet`), file globbing, semantic manifest validation. Keeps runtime stubs free of these dependencies. |
| **`PolyInstall.Cli`** | `polyinstall` executable: `build` and `validate` commands, installer pipeline, AppImage/DMG packaging, signing. References Core + Core.Build. |
| **`PolyInstall.Runtime`** | Published **wizard installer stub**: self-contained, trimmed, single-file Avalonia host. References Core + UI. Also accepts `--silent` to run without the UI. |
| **`PolyInstall.Runtime.Silent`** | Published **UI-less installer stub**: Core only (no Avalonia). Selected when `ui.mode: silent`. |
| **`PolyInstall.UI`** | Avalonia wizard (`MainWindow`, `App`). Reads `InstallBootstrap` populated by the runtime host. |
| **`PolyInstall.Uninstall`** | Windows-only trimmed uninstall host (no appended payload). Reads `.polyinstall/` state from disk. |
| **`PolyInstall.SchemaGen`** | Generates `schema/v1.json` from C# manifest models via NJsonSchema. |
| **`PolyInstall.Core.Tests`** | Unit tests for Core (payload trailer, install/update/uninstall, tasks, PAL behaviour). |
| **`PolyInstall.Core.Build.Tests`** | Tests for YAML parsing, globbing, semantic validation. |

### Dependency graph

```
PolyInstall.Cli ──► PolyInstall.Core.Build ──► PolyInstall.Core
PolyInstall.Runtime ───────► PolyInstall.UI ──► PolyInstall.Core
PolyInstall.Runtime.Silent ───────────────────► PolyInstall.Core
PolyInstall.Uninstall ────────────────────────► PolyInstall.Core
PolyInstall.SchemaGen ────────────────────────► PolyInstall.Core
```

**Design intent:** Wizard and silent stubs depend only on `PolyInstall.Core` (plus UI for the wizard stub). Build-time parsing and validation live in `PolyInstall.Core.Build` and `PolyInstall.Cli` so published stubs stay small and dependency-light.

## Bundle binary format

The CLI does **not** rebuild the stub per package. It copies stub bytes, then appends:

```text
[original stub executable][manifest UTF-8 JSON][compressed zip payload][20-byte footer]
```

Footer layout (little-endian):

| Offset | Size | Content |
|--------|------|---------|
| 0 | 8 | Compressed payload length (`uint64`) |
| 8 | 4 | Manifest length (`uint32`) |
| 16 | 8 | Magic `POLYIN01` |

Implementation: `PolyInstall.Core/Payload/InstallPayloadTrailer.cs`, `InstallBundleReader.cs`, `PayloadArchive.cs`.

The reader checks the physical end of the file first, then scans backward for the magic bytes so **signed** installers still work when signing tools append data after the PolyInstall footer.

Payload compression is **Brotli** or **GZip** (configured by `build.compression`). The compressed blob is a ZIP archive of matched manifest files (paths relative to each `files[].source_dir`). Both formats store ZIP entries and compress the archive as a whole. Stored entries can reduce installer download size and increase the temporary disk space needed during installation. The reader also accepts deflated entries in earlier installers. When the CLI is running on Linux or macOS, each entry records the source file's Unix permission bits and the installer restores them. A Windows build host has no Unix mode to record.

## Manifest pipeline

| Stage | Format | Location |
|-------|--------|----------|
| Authoring | YAML, snake_case keys | User manifest file |
| Parse | C# `InstallManifest` and related models | `PolyInstall.Core/Manifest/` |
| Env substitution | `${VAR}` / `${VAR:-default}` on all string values | `EnvironmentSubstitution` (`PolyInstall.Core.Build/Manifest/`; CLI `build`/`validate` only) |
| JSON Schema validation | `schema/v1.json` | `ManifestJsonValidator` (Cli) |
| Semantic validation | Cross-field rules beyond schema | `ManifestSemanticValidator` (Core.Build) |
| Embedded runtime JSON | snake_case JSON in bundle | Serialized by CLI; read by stub |

The CLI keeps signing configuration on the build host. The runtime manifest omits the signing block.

Regenerate schema after model changes:

```bash
dotnet run --project src/PolyInstall.SchemaGen/PolyInstall.SchemaGen.csproj
```

Commit `schema/v1.json` with the related code changes.

## CLI build pipeline

Entry: `PolyInstall.Cli/Program.cs` → `InstallerBuildPipeline.RunAsync`.

Per `build.targets` entry:

1. Parse YAML and apply environment substitution.
2. Validate against JSON Schema and semantic rules.
3. Glob files from `files[]`; build `PayloadFeatureIndex` when `features` are defined.
4. Resolve stub path: `--stubs`, or `stubs/` next to the CLI, or `<base>/stubs`; optional `build.stub_path` with `{rid}` token.
5. For Windows targets with `register_arp: true`, embed signed `PolyInstall.Uninstall.exe` at `.polyinstall/tools/PolyInstall.Uninstall.exe`.
6. Pack files to zip, compress, append to `PolyInstall.Runtime` stub.
7. Optionally sign (Windows `signtool`, macOS `codesign` / `notarytool`).
8. Optionally package AppImage (`AppImagePackager`, Linux host + `mksquashfs`) or DMG (`DmgPackager`, macOS host + `hdiutil`).

Portable ZIP outputs are created in the CLI from the supplied publish directory. ZIP-only builds skip the installer pipeline and stub lookup. For macOS targets the source may be the `.app` itself or a directory that contains exactly one `.app`; those archives use the native `ditto` tool to preserve the bundle and its metadata. Other targets are packed with Unix permission bits, relative symbolic links, and a ZIP version-made-by of Unix so Linux and macOS extractors can restore executable files.

A direct DMG build with `build.macos.app_bundle` skips the installer stub and payload pipeline. On macOS, `ditto` stages the existing app with its metadata and links, then `hdiutil` creates and verifies the image. The normal DMG signing flow applies.

For signed macOS targets, the CLI removes the original signature from a copy of the stub before appending the bundle.
It extends the Mach-O `__LINKEDIT` segment to include the bundle, then signs and strictly verifies the executable
before publishing it. The new signature follows the existing payload footer. This requires a thin arm64 or x64 stub.
The CLI adds the JIT entitlement to single-file JIT stubs so they can launch under the hardened runtime.

Manifest target tokens map to .NET RIDs via `RidMapping` (e.g. `windows-x64` → `win-x64`).

### SVG logo rasterisation

The runtime stub only decodes raster images, so an SVG `ui.logo_path` is converted to PNG by the CLI (`LogoRasterizer`, using `Svg.Skia`) before the payload is packed, and `logo_path` is rewritten to the PNG.

SkiaSharp needs a native library per host OS. `Svg.Skia` only brings the Windows and macOS ones, so `PolyInstall.Cli.csproj` references `SkiaSharp.NativeAssets.Linux` explicitly; its version must match the `SkiaSharp` version that `Svg.Skia` resolves, so bump both together.

**Risk:** `SkiaSharp.NativeAssets.Linux` links dynamically against the host's `libfontconfig` and `libfreetype`. GitHub's `ubuntu-latest` runners have them, but minimal containers (Alpine, distroless, slim Debian images) usually don't, and SVG conversion (and `LogoRasterizerTests`) then fails with a `DllNotFoundException` for `libSkiaSharp.so`. Either install `fontconfig` and `libfreetype6` on the build host, or switch to `SkiaSharp.NativeAssets.Linux.NoDependencies`, which bundles them. Raster logos are unaffected.

## Runtime installer flow

Entry: `PolyInstall.Runtime/Program.cs` (wizard) or `PolyInstall.Runtime.Silent/Program.cs` (silent).

Shared host logic lives in `InstallerHost` / `SilentInstallRunner` under `PolyInstall.Core/Hosting/`.

1. Read embedded manifest from own executable (`InstallBundleReader.ReadManifestFromSeekableFile`).
2. Create `DefaultPolyInstallPal`; locate existing install via `InstalledProductLocator` (product id / version).
3. On Windows machine-scope installs or Windows services, relaunch elevated via UAC when needed (`IElevationPal`). Silent mode waits for the elevated child and forwards its exit code; the wizard path is fire-and-forget.
4. Decompress payload to temp zip, extract to temp directory (`ZipPayloadExtractor`).
5. `InstallBootstrap.Init(manifest, extractRoot, pal, existingInstall)` — shared state for UI and install logic.
6. Wizard stub: start Avalonia (`PolyInstall.UI`). Silent stub / `--silent`: run `SilentInstallRunner`.

### `ui.mode`

| Value | Stub selected by `polyinstall build` | Behaviour |
|-------|--------------------------------------|-----------|
| `wizard` (default) | `PolyInstall.Runtime` | Interactive Avalonia wizard. Pass `--silent` to skip the UI at runtime. |
| `silent` | `PolyInstall.Runtime.Silent` | Always UI-less. No Avalonia / Skia in the stub (~9 MB smaller). |

Silent CLI arguments: `--silent`, `--install-dir <absolute>`, `--features <a,b\|all\|default>`, `--accept-eula`, `--close-apps`, `--log <absolute>`, `--help`.

Silent exit codes: `0` success, `1` unexpected error, `2` invalid arguments, `3` elevation denied/unsupported/failed, `4` blocking processes, `5` cancelled, `6` EULA not accepted, `7` existing install blocks.

Machine-scope elevation relaunch is **Windows-only**. On Linux/macOS a system-scope service install by a non-root user exits `3` with guidance to re-run under `sudo`.

### Wizard UI

`MainWindow` drives steps from `ui.wizard_steps` (or a default welcome → destination → progress → finish flow). Step types include `welcome`, `eula`, `destination`, `features`, `progress`, `finish`. The `progress` step invokes `InstallCoordinator.Run` on a background thread with progress callbacks.

Feature selection is stored in `InstallBootstrap.SelectedFeatures` and gates file copy, tasks, associations, and services.
The payload feature index matches archive paths by their exact spelling, including case.

### Install coordinator

`InstallCoordinator.Run` orchestrates:

- Resolve install mode (fresh install vs update/repair) from existing `.polyinstall/install-state.json`.
- **Pre-install** tasks (`TaskEngine`).
- Remove stale services from a prior install when updating.
- Copy allowed payload files (core + selected features) via `DirectoryCopy`; prune obsolete files on update.
- **Post-install** tasks.
- Register `file_associations` and `services` from the manifest.
- `InstallFinalizer` — write `.polyinstall/embedded-manifest.json` and `.polyinstall/install-state.json`; on Windows copy uninstall stub to `Uninstall.exe` and register ARP when configured.

If a fresh install is cancelled during file copying, the coordinator removes files it created and restores files it
overwrote. Once copying finishes, setup completes post-install tasks, registration and metadata together.

### Task engine

`TaskEngine` runs manifest `tasks` phases (`pre_install`, `post_install`, `pre_uninstall`, `post_uninstall`). Each task has an `action`, optional `require` (OS predicates via `ConditionEvaluator`), optional `features` gating, and `parameters` with path placeholder expansion.

Supported actions include `create_shortcut`, `write_registry`, `create_desktop_entry`, `set_permissions`, `add_to_path`, `set_environment_variable` and `file_association`, plus `check_prerequisite` for install phases. Platform-specific work is delegated to the PAL. `set_permissions` takes `mode` as an octal chmod value such as `755` or `0644`. `pre_uninstall` and `post_uninstall` accept only `file_association`. The validator reports any other action in those phases as `PI204`.

`set_environment_variable` accepts a name, a value with path placeholders and an optional scope that defaults to user. Windows uses the registry. Linux and macOS write a marked, shell-quoted export to a user profile. Linux machine exports use individual `/etc/profile.d/*.sh` fragments and require root.

Install state records the prior managed value and a hash of the value installed by PolyInstall. The PAL keeps a separate ownership hash in the registry on Windows and in a separate file in the user home or Linux machine profile directory on POSIX. User records are tied to the installing account. A claim per scope and variable prevents another installation from managing the same name, and a platform lock serialises changes to the scope through the journal. Update and repair keep the prior managed value while PolyInstall owns the current value. Removing the task on update or running the uninstall coordinator restores the prior managed value if the current value still matches. User profile assignments outside the managed export remain in place.

Prerequisite checks use the existing OS predicate and feature gating. The PAL looks for a file or scans absolute PATH entries for an executable name without launching it. The coordinator sends warnings to the progress log and returns them for the wizard finish page. An explicit `on_failure: abort` is limited to `pre_install` and fails before the payload copy.

## Platform abstraction layer (PAL)

`IPolyInstallPal` (`PolyInstall.Core/Pal/`) exposes OS-specific capabilities:

| Capability | Windows | Linux | macOS |
|------------|---------|-------|-------|
| Shortcuts | `.lnk` via PowerShell | symlink / wrapper | symlink / wrapper |
| Registry | `WindowsRegistryPal` | — | — |
| Desktop entries | — | `LinuxDesktopEntryPal` | — |
| File permissions | — | `PosixFilePermissionsPal` | `PosixFilePermissionsPal` |
| File associations | `WindowsFileAssociationPal` | `LinuxFileAssociationPal` | `MacOsFileAssociationPal` |
| Services | `WindowsServiceManagerPal` (`sc.exe`) | `LinuxSystemdServiceManagerPal` | `MacOsLaunchdServiceManagerPal` |
| PATH | `PathPal` | `PathPal` | `PathPal` |
| Environment variables | `WindowsEnvironmentVariablePal` | `PosixEnvironmentVariablePal` (user and machine) | `PosixEnvironmentVariablePal` (user) |
| Elevation | `WindowsElevationPal` (UAC `runas`) | `PosixElevationPal` (detect root; no auto-sudo) | `PosixElevationPal` |

`DefaultPolyInstallPal` wires implementations based on `OperatingSystem` checks. Path placeholders (`{AppDir}`, `{ProgramFiles}`, `{LocalAppData}`, `{UserHome}`, `{Desktop}`) are expanded via `InstallPathResolver` / PAL `AppDir`. `{LocalAppData}` resolves to .NET's local application-data directory (and falls back to the user home directory when unavailable).

## Install state

After a successful install or update, PolyInstall writes under `<install-dir>/.polyinstall/`:

| File | Purpose |
|------|---------|
| `install-state.json` | Product id, version, install location, scope, payload file list, selected features, registered services, PATH additions, managed environment variables, ARP key path |
| `embedded-manifest.json` | Runtime manifest JSON for uninstall and future updates |
| `tools/PolyInstall.Uninstall.exe` | Bundled uninstall host (Windows, when ARP enabled) |

`InstalledProductLocator` uses this state to detect existing installs and enable update/repair flows.
Each JSON file is written to a temporary sibling and then atomically replaced.

## Windows uninstall host

`PolyInstall.Uninstall` is a separate trimmed executable with **no** appended bundle. Flow:

1. Parse `--uninstall` / `--quiet` / optional `--install-location`.
2. Read state and embedded manifest from `.polyinstall/`.
3. Relaunch elevated if system-scope Windows services or machine-scope environment variables were registered.
4. `UninstallCoordinator.Run` — uninstall tasks, unregister associations, stop/remove services, restore environment variables, remove PATH entries,
   unregister from Add/Remove Programs, and delete recorded payload and installer files. Remove the install directory
   only if it is empty. If a legacy install has no file inventory, retain its payload files.

On Linux and macOS the wizard and silent installer stubs accept `--uninstall --install-dir <absolute-directory>`. They read the original bundle manifest without extracting the payload, check the installed version and scope, and invoke the same coordinator. Windows uses the separate uninstall host.

## Stub publishing

Stubs are published per .NET RID before building installers:

```bash
dotnet publish src/PolyInstall.Runtime/PolyInstall.Runtime.csproj -c Release -r win-x64 -o stubs/win-x64
dotnet publish src/PolyInstall.Runtime.Silent/PolyInstall.Runtime.Silent.csproj -c Release -r win-x64 -o stubs/win-x64
```

Windows targets with `register_arp: true` also need the uninstall stub in the same folder:

```bash
dotnet publish src/PolyInstall.Uninstall/PolyInstall.Uninstall.csproj -c Release -r win-x64 -o stubs/win-x64
```

The release workflow publishes this helper as a size-optimised Native AOT executable on a Windows runner.
The command above builds the managed single-file helper for local or cross-platform development.

Expected layout:

```text
stubs/
  win-x64/
    PolyInstall.Runtime.exe
    PolyInstall.Runtime.Silent.exe
    PolyInstall.Uninstall.exe    # Windows + register_arp
  win-arm64/
    PolyInstall.Runtime.exe
    PolyInstall.Runtime.Silent.exe
    PolyInstall.Uninstall.exe    # Windows + register_arp
  linux-x64/
    PolyInstall.Runtime
    PolyInstall.Runtime.Silent
  linux-arm64/
    PolyInstall.Runtime
    PolyInstall.Runtime.Silent
  osx-arm64/
    PolyInstall.Runtime
    PolyInstall.Runtime.Silent
```

Both runtime stubs default to single-file, self-contained, and trimmed publishing (`PublishSingleFile`, `PublishTrimmed`, `SelfContained`, `EnableCompressionInSingleFile`) for local and cross-platform builds. The release workflow publishes `PolyInstall.Runtime.Silent` as a size-optimised Native AOT executable (`-p:PublishAot=true -p:OptimizationPreference=Size -p:PublishSingleFile=false`) on native Windows, Linux, and macOS runners, including the `win-arm64` and `linux-arm64` legs.

On `osx-*` publishes, `ThinMacOsNatives.targets` thins universal `.dylib` files (Skia, HarfBuzz, AvaloniaNative) to the RID architecture via `lipo` / `llvm-lipo` before single-file bundling. Opt out with `-p:PolyInstallThinMacNatives=false`. Cross-compiling from Linux without LLVM skips thinning with a high-importance message; release CI installs LLVM and asserts the result.

### Local smoke test

```bash
dotnet publish src/PolyInstall.Runtime/PolyInstall.Runtime.csproj -c Release -r win-x64 -o stubs/win-x64
dotnet publish src/PolyInstall.Runtime.Silent/PolyInstall.Runtime.Silent.csproj -c Release -r win-x64 -o stubs/win-x64
dotnet publish src/PolyInstall.Uninstall/PolyInstall.Uninstall.csproj -c Release -r win-x64 -o stubs/win-x64
dotnet run --project src/PolyInstall.Cli/PolyInstall.Cli.csproj -- build examples/polyinstall.sample.yaml --base examples --stubs stubs
```

Run the produced binary on a matching OS. Linux AppImage requires `mksquashfs` on a Linux host; macOS DMG requires `hdiutil` on macOS.

## Release artifacts

Releases are produced by `.github/workflows/generate-release.yml` when `src/Directory.Build.props` `<Version>` has no matching `v<Version>` tag on the remote.

| Artifact | Contents |
|----------|----------|
| `polyinstall-<rid>-<tag>.zip` | Self-contained CLI, `schema/v1.json`, `stubs/` for that zip's host RID |
| `stubs-<rid>-<tag>.zip` | Cross-target stub folders for building installers for other RIDs |
| `SHA256SUMS.txt` | Checksums for release zips |

Release RIDs are `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, and `osx-arm64`.

Bump `<Version>` in `src/Directory.Build.props` to trigger a new release. Pre-releases are marked when the version contains `-alpha` or `-beta`.

## Testing

| Project | Focus |
|---------|-------|
| `PolyInstall.Core.Tests` | Payload trailer scanning, bundle read, install/update/uninstall coordinators, tasks, feature filtering, path resolution |
| `PolyInstall.Core.Build.Tests` | YAML parsing, glob resolver, semantic validation |

Run all tests:

```bash
dotnet test src/PolyInstall.slnx -c Release
```

CI runs tests on Ubuntu and macOS before release publish. Coverage uses Cobertura under `src/coverage/<test-project>/` when `/p:CollectCoverage=true` is set.
