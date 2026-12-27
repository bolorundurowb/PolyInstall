---
title: "Build options"
---

## build

`build` controls what PolyInstall creates. This is where you choose output folders, compression, target operating systems, and optional native packaging formats.

| Option | Type | What it does | How to choose |
| --- | --- | --- | --- |
| `build.output_dir` | string | Directory where generated installers are written, resolved relative to `--base`. | Use `dist` unless your release pipeline expects another folder. |
| `build.output_name` | string or null | Optional output filename template for the installer binary. Supports `{name}`, `{version}`, and `{target}`; defaults to `{name}-{target}`. Characters that are invalid in file names are replaced. AppImage and DMG files are always named `<name>-<target>`. Portable ZIPs use the template when set, then append `-portable.zip`; otherwise they are named `<name>-<version>-<target>-portable.zip`. | Use it when your release pipeline needs predictable names such as `{name}-{version}-{target}`. |
| `build.compression` | string | Compression format for the ZIP payload appended to the installer stub. Defaults to `brotli`. | Both formats compress the whole ZIP to reduce download size. Allow temporary disk space for the ZIP and the extracted files. |
| `build.targets` | array of strings | Installer targets to produce: `windows-x64`, `windows-arm64`, `linux-x64`, `linux-arm64`, `osx-x64`, or `osx-arm64`. Release archives ship stubs for `windows-x64`, `linux-x64`, and `osx-arm64`; publish your own stubs for the others. | Start with the OS you can test locally. Add more once the manifest works. |
| `build.installer_target` | string or null | Optional target hint used by the runtime when it needs one specific installer target context. | Most users can leave this empty; the CLI sets target context while building each output. |
| `build.stub_path` | string or null | Advanced override: the full path to the stub executable, with `{rid}` replaced by the .NET RID. It replaces the `stubs/<rid>/PolyInstall.Runtime[.Silent]` lookup, so point it at the silent stub when `ui.mode` is `silent`. Relative paths resolve against the current working directory, not `--base`. | Leave empty when using release zips and their `stubs/` layout. If you use it, prefer an absolute path or a `${VAR}` substitution. |
| `build.windows` | object or null | Windows-specific install and Add/Remove Programs options. | Use it when building Windows installers, especially if you want ARP registration. |
| `build.linux` | object or null | Linux-specific packaging options. | Use it when you want an AppImage in addition to the raw Linux installer. |
| `build.macos` | object or null | macOS-specific packaging options. | Use it when you want a DMG in addition to the raw macOS installer, or a direct DMG from `app_bundle`. |
| `build.portable_zip` | object or null | Optional portable ZIP output from a publish directory. `mode` is `alongside` (default) or `only`. | Use it when a release also needs an installation-free ZIP. ZIP-only builds do not need installer files or stubs. |
| `build.signing` | object or null | Optional Windows and macOS signing configuration. | Leave empty for unsigned installers. Configure only the platform blocks you intend to sign. |

## Windows options

`install_scope: user` (the default) installs per user under the local application-data directory (the same root as `{LocalAppData}`) and writes registration under HKCU. Use it for most desktop apps because it avoids administrator prompts. Prefer `default_path: "{LocalAppData}/YourApp"` so the destination step matches that default.

`install_scope: machine` defaults under Program Files, writes under HKLM, and relaunches the installer through UAC. Use it only when the app must be available to every user on the machine.

`register_arp: true` (the default) adds the app to Add/Remove Programs and installs the dedicated `Uninstall.exe`. It needs `PolyInstall.Uninstall.exe` in the stubs folder; set `false` to skip both.

## Linux options

`package: none` creates the raw Linux installer binary. `package: appimage` also wraps it as an AppImage for a more familiar Linux distribution format.

AppImage output must run on Linux with `mksquashfs` installed.

## macOS options

`package: none` creates the raw macOS installer binary. `package: dmg` also creates a compressed DMG beside it. Set `app_bundle` to package a pre-built `.app` directly into a DMG with one macOS target. The DMG preserves the app bundle and includes an Applications shortcut. Installer files and stubs are optional. Existing DMG signing and notarisation settings apply.

DMG output must run on macOS because PolyInstall invokes `hdiutil`.

## Portable ZIP

Set `build.portable_zip.source_dir` to a publish directory relative to the build base. `mode: alongside` emits a ZIP with the installer; `mode: only` produces the ZIP without installer files or stubs. With multiple targets, include `{target}` in `source_dir`.

macOS portable ZIPs must be built on macOS. Point `source_dir` at the signed `.app`, or at a directory that contains exactly one `.app`.
