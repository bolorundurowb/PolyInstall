---
title: "Release notes"
---

Full release artefacts are on [GitHub Releases](https://github.com/bolorundurowb/PolyInstall/releases). Manifests written for v2.0.0 keep working on later versions unless a note below says otherwise.

## [v3.2.0](https://github.com/bolorundurowb/PolyInstall/releases/tag/v3.2.0)

*   Build versioned portable ZIPs alongside installers or on their own with `build.portable_zip`.
*   Package pre-built macOS app bundles directly into a DMG with `build.macos.app_bundle`, including an Applications shortcut.
*   Improve macOS signing for installers containing appended payloads.
*   Show the current wizard step, product branding and clearer action labels, with explicit licence acceptance and improved destination validation.
*   Recover from installation errors and open the finish page after successful installation.
*   Use product-specific Windows uninstall confirmation with No as the default response; quiet uninstall skips the prompt.
*   Both new packaging options are optional, and existing manifests continue to work.

## v3.1.0

*   Installer stubs use source-generated JSON metadata with reflection fallback disabled, which reduces their size.
*   Release builds publish the silent stub and the Windows uninstall helper with size-optimised Native AOT.
*   Release builds trim the `polyinstall` CLI. In a local win-x64 build the CLI drops from about 47 MiB to about 20 MiB.
*   Brotli and GZip payloads store ZIP entries before compression, which reduces installer size. Allow temporary disk space for the ZIP and the extracted files.
*   Manifests, installer bundles, and install state formats are unchanged.

## v3.0.0

*   Build the self-contained CLI and installers with .NET 11.
*   Use `check_prerequisite` to warn when a command or file is missing or to stop setup before copying payload files.
*   Set persistent user environment variables on Windows, Linux and macOS. Windows and Linux also support machine scope. Use the original account for repair or uninstall when setup manages user-scope variables.
*   On Linux and macOS, uninstall with the original installer and `--uninstall --install-dir <absolute-directory>`. Uninstall and updates that remove an environment variable task clean up settings the installation still owns.
*   Uninstall preserves unrelated files and retains payload files from legacy installations that lack a file inventory.
*   Cancelling a fresh installation during file copying restores overwritten files and removes newly copied files.
*   Signing settings stay on the build host, and each install metadata file is written atomically.
*   Feature payload paths match by exact spelling, including case.

## v2.3.0

*   `ui.mode: silent` and a new console stub, `PolyInstall.Runtime.Silent`, about 9 MB smaller than the wizard stub.
*   Unattended installs from either stub with `--silent`, `--install-dir`, `--features`, `--accept-eula`, `--close-apps`, and `--log`, plus documented exit codes.
*   Windows elevation relaunches wait for the elevated child and forward its exit code.
*   Cancelling a fresh install removes the partly installed files.
*   SVG `ui.logo_path` files are rasterised to PNG at build time.
*   macOS stubs are thinned to a single architecture, reducing their size.
*   Warning diagnostics (first: `PI145`) that do not fail `validate` or `build`.
*   Unix permission bits are kept when the installer is built on Linux or macOS. `set_permissions` applies octal modes such as `755`.
*   `services` load from the YAML manifest.
*   `validate` rejects install-only actions in uninstall phases (`PI204`).
*   Installer size optimisations and dependency updates.

## v2.2.0 (26 Jul 2026)

*   Install-only actions in uninstall phases are rejected at run time instead of running.
*   Symlink shortcuts are rolled back when an install fails.
*   The Windows uninstaller copy and Add/Remove Programs entry are rolled back on failure.
*   Payload compression can be cancelled.
*   Empty directories in the payload are kept.

## v2.1.1 (19 Jul 2026)

*   Detects applications running from the install location before replacing files, with a close-and-continue option.

## v2.1.0 (17 Jul 2026)

*   `{LocalAppData}` placeholder and per-user Windows installs default to it.
*   `validate` and `build` report every diagnostic in one pass.
*   `ui.show_logs` to show or hide the progress log.

## v2.0.1 (14 Jul 2026)

*   Clearer errors from the `setup-polyinstall` GitHub Action.

## v2.0.0 (07 Jun 2026)

*   Optional components through `features` and the `features` wizard step.
*   Service and daemon registration across Windows, systemd, and launchd.
*   The `setup-polyinstall` GitHub Action.
*   Improved file association handling.
