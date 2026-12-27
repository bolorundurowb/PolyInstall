---
title: "Install PolyInstall"
---

The recommended path is to download a release build of the CLI. Release archives are self-contained, so users do not need the .NET SDK just to build installers from manifests.

## Before you begin

Choose a release archive matching your 64-bit build machine. The CLI and installer stubs are self-contained. For the first tutorial you only need the host archive and a small payload directory. Additional target stubs and native packaging tools are described in the [platform compatibility guide](/PolyInstall/reference/compatibility/).

## Download a release archive

Open the [PolyInstall releases page](https://github.com/bolorundurowb/PolyInstall/releases) and download the archive that matches your build machine, such as `polyinstall-win-x64-<tag>.zip`, `polyinstall-linux-x64-<tag>.zip`, or `polyinstall-osx-arm64-<tag>.zip`. Each CLI archive includes the runtime stub for that same RID; download a separate `stubs-<rid>-<tag>.zip` archive when you need to build a different target from the same host. Verify downloads against `SHA256SUMS.txt`, which is published with every release.

```bash
# Example layout after extracting polyinstall-win-x64-<tag>.zip
polyinstall-win-x64/
  polyinstall.exe                      # polyinstall on Linux/macOS
  schema/v1.json
  stubs/
    win-x64/
      PolyInstall.Runtime.exe          # wizard stub (ui.mode: wizard, the default)
      PolyInstall.Runtime.Silent.exe   # silent stub (ui.mode: silent)
      PolyInstall.Uninstall.exe        # Windows only; embedded when register_arp is true

# Optional: extract stubs-linux-x64-<tag>.zip or stubs-osx-arm64-<tag>.zip under the
# same stubs/ root to build those targets from this host:
#   stubs/linux-x64/PolyInstall.Runtime
#   stubs/linux-x64/PolyInstall.Runtime.Silent
```

```bash
# Verify a download (Linux/macOS)
sha256sum --ignore-missing -c SHA256SUMS.txt     # or: shasum -a 256 -c SHA256SUMS.txt

# Confirm the CLI runs
./polyinstall --version
```

## Verify the download on Windows

Use PowerShell to compare the downloaded ZIP checksum with SHA256SUMS.txt, then run the extracted CLI.

```powershell
Get-FileHash .\polyinstall-win-x64-v3.2.0.zip -Algorithm SHA256
.\polyinstall.exe --version
```

## Add the CLI to your shell

Either run `polyinstall` from the extracted folder or add that folder to `PATH`.

```powershell
# PowerShell example for the current session
$env:PATH = "C:\Tools\polyinstall;$env:PATH"

# Confirm the command is visible
polyinstall --version
```

## Connect your editor to the schema

Add the schema comment to the top of each manifest for completions and validation in YAML-aware editors.

```yaml
# yaml-language-server: $schema=https://bolorundurowb.github.io/PolyInstall/schema/v1.json
```

## Validate before building

Both `validate` and `build` run JSON Schema checks and semantic checks together after YAML parsing and environment substitution. You get every reported issue in one run — stable `error[PIxxx]` and `warning[PIxxx]` codes, manifest paths, YAML carets when the location can be mapped, and actionable help notes — so you can fix schema typos and semantic rules without going back and forth between commands. Errors fail the command; warnings are printed but do not. See [diagnostic codes](/PolyInstall/reference/diagnostics/) for the full list.

```bash
polyinstall validate manifest.yaml --base ./release-input
polyinstall build manifest.yaml --base ./release-input
```

```text
# Example validation report shape
error[PI005]: unknown property at '/typo_section'
  --> manifest.yaml:12:1
   |
12 | typo_section: true
   | ^^^^^^^^^^^^
   |
   = help: Remove the unknown property or correct its spelling.

error[PI171]: tasks.post_install[0]: write_registry uses HKLM, but install_scope is 'user'. Use HKCU or change install_scope to 'machine'.
  --> manifest.yaml:88:5
   |
88 |     key_path: HKLM\Software\MyApp
   |     ^^^^^^^^
   |
   = help: Use HKCU, or set build.windows.install_scope to 'machine'.

error: manifest validation failed with 2 errors
```

```text
# A warning on its own does not fail validation
warning[PI145]: ui.mode is 'silent' and wizard_steps includes an 'eula' step. Every unattended run will require --accept-eula.
  --> manifest.yaml:14:3
   |
14 |   mode: silent
   |   ^^^^
   |
   = help: Pass --accept-eula to the silent installer, or remove the eula step when packaging for unattended deployment.

warning: manifest validation completed with 1 warning
Manifest is valid.
```

## For source builds

*   .NET SDK 11.x, aligned with the repository target framework. This is only needed to build PolyInstall itself, never to build or run your installers.
*   Git for cloning and contributing.
*   `lipo` (macOS) or `llvm-lipo` (Linux) when publishing `osx-*` wizard stubs, so native libraries are thinned to one architecture. Without it, thinning is skipped and the stub is larger.

## Build from source

Contributors can build the CLI and publish runtime stubs directly from the repository. Stubs must be published as single-file, self-contained executables; the build rejects multi-file publishes (a sidecar `.dll` next to the stub) and suspiciously small stubs with a message showing the correct command.

```bash
git clone https://github.com/bolorundurowb/PolyInstall.git
cd PolyInstall

dotnet restore src/PolyInstall.slnx
dotnet build src/PolyInstall.slnx -c Release --no-restore

# Publish the wizard stub, the silent stub, and the Windows uninstaller
dotnet publish src/PolyInstall.Runtime/PolyInstall.Runtime.csproj -c Release -r win-x64 -o stubs/win-x64
dotnet publish src/PolyInstall.Runtime.Silent/PolyInstall.Runtime.Silent.csproj -c Release -r win-x64 -o stubs/win-x64
dotnet publish src/PolyInstall.Uninstall/PolyInstall.Uninstall.csproj -c Release -r win-x64 -o stubs/win-x64

# macOS stubs: universal native libraries are thinned to the RID's architecture automatically.
# Opt out with -p:PolyInstallThinMacNatives=false, or point at a specific tool with -p:PolyInstallLipoTool=llvm-lipo.
dotnet publish src/PolyInstall.Runtime/PolyInstall.Runtime.csproj -c Release -r osx-arm64 -o stubs/osx-arm64

# Build the sample installer
dotnet run --project src/PolyInstall.Cli/PolyInstall.Cli.csproj -- build examples/polyinstall.sample.yaml --base examples --stubs stubs
```
