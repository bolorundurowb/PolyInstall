# Changelog

## Unreleased

- Publish self-contained CLI archives and installer stubs for `win-arm64` and `linux-arm64`, so `windows-arm64` and `linux-arm64` manifests can be built from the official release assets.

## 3.0.0

- Build the self-contained CLI and installers with .NET 11.
- Add `check_prerequisite` to warn when a command or file is missing, or optionally stop setup before files are copied.
- Use `set_environment_variable` to set persistent user environment variables on Windows, Linux and macOS. Machine scope is available on Windows and Linux. Repair and uninstall must run under the account that installed any user-scope variables.
- Uninstall on Linux and macOS by running the original installer with `--uninstall --install-dir <absolute-directory>`. Uninstall and updates that remove an environment variable task clean up settings the installation still owns.
- Preserve unrelated files during uninstall by deleting only recorded payload and installer-owned files. Legacy installations without a file inventory retain their payload files.
- Restore overwritten files and remove newly copied files if a fresh installation is cancelled during file copying.
- Keep signing settings on the build host and write each install metadata file atomically.
- Match feature payload paths by exact spelling, including case.

For published versions, see [GitHub Releases](https://github.com/bolorundurowb/PolyInstall/releases).
