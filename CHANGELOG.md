# Changelog

## Unreleased

- Add `check_prerequisite` to warn when a command or file is missing, or optionally stop setup before files are copied.
- Set persistent user environment variables on Windows, Linux and macOS. Machine scope is available on Windows and Linux. Repair and uninstall must run under the account that installed any user-scope variables.
- Uninstall on Linux and macOS by running the original installer with `--uninstall --install-dir <absolute-directory>`. Uninstall and updates that remove an environment variable task clean up settings the installation still owns.

For published versions, see [GitHub Releases](https://github.com/bolorundurowb/PolyInstall/releases).
