---
title: "Signing options"
---

## build.signing

`build.signing` is optional. It is validated only when present, so unsigned installers require no signing configuration. Platform signing blocks should reference existing certificate stores, files, keychains, or CI secrets rather than storing credentials in the manifest. Signing settings stay on the build host.

| Block | Important fields | Allowed values and combinations |
| --- | --- | --- |
| `build.signing.windows` | `tool_path`, one of `certificate_path`, `certificate_thumbprint`, or `certificate_subject`, optional `store_name`, `store_location`, `certificate_password_env`, `timestamp_url`, digest algorithms. | Use with `windows-*` targets. `store_location` is `current_user` or `local_machine`. Digest algorithms are `sha1`, `sha256`, `sha384`, or `sha512`. |
| `build.signing.macos` | `identity`, optional `codesign_path`, `xcrun_path`, `keychain`, `timestamp`, `options`, `notarization_profile`, `staple`. | Use with `osx-*` targets. Notarisation requires `build.macos.package: dmg` because the DMG is what gets submitted and stapled. |
| `build.signing.linux` | No supported fields. | Do not configure this block. Use external detached signing or checksums after the build if your Linux release process requires them. |
