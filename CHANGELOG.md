# Changelog

## Unreleased

- Add `check_prerequisite` to warn when a command or file is missing, or optionally stop setup before files are copied.

- Windows installers can set persistent user or machine environment variables with `set_environment_variable`. Uninstall restores the previous value if the installer still owns the current value. Repair and uninstall must run under the Windows account that installed any user-scope variables.

For published versions, see [GitHub Releases](https://github.com/bolorundurowb/PolyInstall/releases).
