---
title: "Platform compatibility"
---

## What can be used together?

| Feature | Allowed with | Not allowed or ignored | Validation note |
| --- | --- | --- | --- |
| `build.signing.windows` | `windows-*` targets, ARP registration, PFX files, or Windows certificate store references. | Linux/macOS-only target lists. | Requires exactly one identity source and rejects plaintext `certificate_password`. |
| `build.signing.macos` | `osx-*` targets and optional `build.macos.package: dmg`. | Windows/Linux-only target lists. | `identity` is required. `notarization_profile` requires `package: dmg`. |
| `build.signing.linux` | External signing workflows after PolyInstall finishes. | Manifest-based Linux executable signing. | Rejected by semantic validation because Linux has no single platform signing equivalent here. |
| `build.linux.package: appimage` | `linux-x64` or `linux-arm64` targets on a Linux build host. | Windows/macOS hosts for AppImage creation. | Requires `mksquashfs`; raw Linux installer output is still created first. |
| `build.macos.package: dmg` | `osx-x64` or `osx-arm64` targets on macOS. | Windows/Linux hosts for DMG creation. | Requires `hdiutil`. DMG signing/notarisation happens after packaging. Optional `build.macos.app_bundle` packages a pre-built `.app` directly. |
| `build.portable_zip` | Any supported target. macOS portable ZIPs require a macOS build host. | macOS portable ZIP creation on Windows or Linux hosts. | `source_dir` is required. With multiple targets, include `{target}`. For macOS, point at the `.app` or a directory that contains exactly one `.app`. |
| `add_to_path` task | `scope: user` with any install scope; `scope: machine` with machine installs. | `scope: machine` in a user-scope Windows install. | Machine PATH changes require `build.windows.install_scope: machine`. |
| `set_environment_variable` task | User scope on all three platforms. Machine scope on Windows and Linux with a machine install. | Machine scope on macOS. | Linux machine changes require root and apply to shells that source `/etc/profile.d`. |
| `ui.mode: silent` | Every target, every install scope, features, services, and signing. | Interactive wizard steps are not shown; `theme`, `logo_path`, and step titles have no visible effect. | An `eula` step produces warning `PI145`: every unattended run must pass `--accept-eula`. |
| `services` on Windows | `scope: system` (the default) with any install scope. | `scope: user`. | Rejected with `PI185`. A Windows system service makes the installer and uninstaller request elevation. |
| `services` on Linux/macOS | `scope: user` or `scope: system`. | Automatic `sudo`: PolyInstall never escalates on POSIX. | System-scope services need the installer to run as root; a silent run without root exits with code `3`. |
| `pre_uninstall` / `post_uninstall` | `file_association` (unregisters on uninstall). | All other task actions. | Rejected by validation with PI204. |
