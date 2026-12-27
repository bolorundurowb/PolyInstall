---
title: "Sign your releases"
---

## Optional installer signing

Signing is opt-in. If `build.signing` is omitted, PolyInstall produces unsigned installers. If you configure a platform signing block, the build validates that the required identity reference is present and signs only the matching platform artifacts. Do not put plaintext private keys or account passwords in YAML.

## Windows signing

Windows uses `signtool` from `PATH` or `tool_path`. Configure exactly one identity source: `certificate_path`, `certificate_thumbprint`, or `certificate_subject`. Certificate passwords must come from `certificate_password_env`.

## macOS signing and notarisation

macOS uses `codesign` with an `identity`. DMG builds can also use an Apple notarytool keychain profile through `notarization_profile`; PolyInstall submits and staples when that profile is configured. Linux signing is not built in.

```yaml
build:
  signing:
    windows:
      certificate_thumbprint: "0123456789abcdef..."
      store_name: My
      store_location: current_user
      timestamp_url: "http://timestamp.digicert.com"
    macos:
      identity: "Developer ID Application: Example Corp"
      keychain: "${MACOS_KEYCHAIN_PATH}"
      notarization_profile: "polyinstall-notary"
```
