---
title: "Troubleshooting"
---

Most build failures come from missing stubs, schema mismatches, host-specific packaging tools, or file globs that do not match the intended payload directory.

The build says the stub cannot be found.

Confirm that the resolved stubs root contains `stubs/<rid>/PolyInstall.Runtime` (or `PolyInstall.Runtime.exe`) for wizard mode, or `PolyInstall.Runtime.Silent` (or `.exe`) for `ui.mode: silent`. Windows targets with `register_arp` (on by default) also need `stubs/<rid>/PolyInstall.Uninstall.exe`. Run `polyinstall build --verbose` to see which stubs folder was chosen, and check that you extracted the matching `stubs-<rid>` archive when building for another OS.

The build says the stub is a multi-file publish or is too small.

Installers embed only the stub executable, so it must be published single-file and self-contained. Re-publish with `--self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true`; the error message prints the exact command for your stub.

Do my users need .NET, Node, Python, or anything else to run the installer?

No. Installers are self-contained native executables. Your application may of course have its own runtime requirements; bundle that runtime in the payload or tell users what to install.

A silent install returned a non-zero exit code.

Look the code up in the [exit code table](/PolyInstall/experience/silent/#exit-codes), then read the end of the log; its path is printed on the first line of output. The most common causes are a missing `--accept-eula` (`6`), the app still running (`4`), and a relative `--install-dir` or `--log` path (`2`).

On Windows, the wizard installer with `--silent` returns immediately and `$LASTEXITCODE` is empty.

The wizard stub is a GUI-subsystem program, so shells do not wait for it. Use `Start-Process … -Wait -PassThru` and read `ExitCode`, or build with `ui.mode: silent`, which produces a console program.

Running the new version installed side by side instead of updating.

The product identity changed. Identity comes from `metadata.id`, or from `metadata.name` plus `metadata.publisher` when `id` is not set. Keep these identical across releases; set `metadata.id` explicitly to make renames safe.

The installer says applications are running from the install location.

Files cannot be safely replaced while the app is running. Close the app, choose _Close applications and continue_ in the wizard, or pass `--close-apps` to a silent install.

How do I uninstall on Linux or macOS?

On Linux and macOS, run the original installer with `--uninstall --install-dir <absolute-directory>`. On Windows, use Add/Remove Programs or `Uninstall.exe --uninstall`.

SVG logo conversion fails on Linux with `DllNotFoundException` for `libSkiaSharp`.

The CLI's SVG renderer needs `libfontconfig` and `libfreetype`, which slim containers (Alpine, distroless, `-slim` Debian images) usually leave out. Install `fontconfig` and `libfreetype6` (or your distribution's equivalents), or switch `ui.logo_path` to a PNG.

My manifest fails schema validation.

Use `polyinstall validate manifest.yaml` and check that keys use snake\_case. Add the `yaml-language-server` schema comment so your editor catches issues before the CLI runs. The CLI reports schema and semantic errors together using `error[PIxxx]` blocks, including manifest paths, YAML carets when the location can be mapped, help notes, and a final error count. Fix every listed issue in one pass, then run validation again. Look codes up in [diagnostic codes](/PolyInstall/reference/diagnostics/).

Where should a per-user Windows app install by default?

Use `build.windows.install_scope: user` and set the destination step `default_path` to `"{LocalAppData}/YourApp"`. That matches PolyInstall's Windows user-scope default root and avoids requesting administrator rights for typical desktop apps.

No files are included in the installer.

Check `files[].source_dir` relative to `--base`, then review `include` and `exclude` glob patterns. Start with `"**/*"` and narrow the match once the build works.

AppImage, DMG, or portable ZIP output is missing.

AppImage output requires a Linux host with `mksquashfs`. DMG output requires macOS with `hdiutil`. A macOS portable ZIP also requires a macOS host and a `.app` bundle. Cross-building the raw installer binary is separate from host-native packaging.

Windows shortcuts or registry tasks fail.

Check paths after placeholder expansion, confirm the install has sufficient permissions, and remember that `install_scope: machine` writes to HKLM and requires elevation. For shortcuts, use the current parameters `target_path`, `name`, and `location`; older `shortcut_path` examples are no longer accepted.

Signing is configured but the build fails.

Signing runs only when `build.signing.windows` or `build.signing.macos` is present. Windows needs `signtool` and exactly one identity source. macOS needs `codesign` and an `identity`. Notarisation requires a DMG package and a notarytool keychain profile. Linux signing is not supported in the manifest.

Can I combine machine install scope with PATH changes?

Yes, but only deliberately. `add_to_path` defaults to `scope: user`. If you set `scope: machine`, also set `build.windows.install_scope: machine` and expect the Windows installer to require elevation.

Can I put secrets in environment variables?

Do not use PolyInstall manifests for runtime secrets. Environment substitution happens before the manifest is embedded in the installer, so substituted values can be inspected from the final binary. Signing passwords are the exception: reference them by name with `certificate_password_env`, so the value is read only while signing and never embedded.

Uninstall fails with "Task action '…' is not valid in uninstall phase".

`polyinstall validate` reports this as `PI204`. `pre_uninstall` and `post_uninstall` accept only `file_association`. Remove other actions from those phases; PATH entries, services, associations, and files are cleaned up automatically.
