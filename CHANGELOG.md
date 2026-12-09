# Changelog

## Unreleased

- Set persistent user environment variables on Windows, Linux and macOS. Machine scope is available on Windows and Linux. Repair and uninstall must run under the account that installed any user-scope variables.
- Uninstall on Linux and macOS by running the original installer with `--uninstall --install-dir <absolute-directory>`. Uninstall and updates that remove an environment variable task clean up settings the installation still owns.

For published versions, see [GitHub Releases](https://github.com/bolorundurowb/PolyInstall/releases).
