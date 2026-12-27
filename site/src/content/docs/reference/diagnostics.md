---
title: "Diagnostic codes"
---

Codes are stable, so you can search for them, mention them in issues, or match on them in CI logs. Codes `PI001`–`PI005` come from JSON Schema validation; the rest come from semantic checks. Everything is an error unless marked as a warning.

| Code | Area | Meaning |
| --- | --- | --- |
| `PI001` | Schema | The manifest is empty, or schema validation failed for a reason not covered below. |
| `PI002` | Schema | A required property is missing. |
| `PI003` | Schema | A value is not one of the allowed enum values (for example `ui.mode`). |
| `PI004` | Schema | A value has the wrong type (for example a string where a list is expected). |
| `PI005` | Schema | Unknown property — usually a typo or camelCase instead of snake\_case. |
| `PI101`, `PI102` | metadata | `metadata.name` or `metadata.version` is empty. |
| `PI103`, `PI104` | build | `build.targets` is empty or contains an unknown target token. |
| `PI105` | build | `build.compression` is not `brotli` or `gzip`. |
| `PI106`–`PI109` | files | `files` is empty; a `source_dir` is absolute or contains `..`; or an entry has no `include` patterns. Empty `files` is allowed for a direct macOS `app_bundle` DMG or `portable_zip.mode: only`. |
| `PI110`–`PI113` | features | A feature id is empty or duplicated; a `features` reference names an unknown id; or features are referenced but none are declared. |
| `PI114` | build | `build.macos.app_bundle` is not a relative `.app` directory, `package` is not `dmg`, or the manifest does not use exactly one macOS target. |
| `PI115`–`PI117` | build | `build.portable_zip.mode` is not `alongside` or `only`; `source_dir` is missing or not a relative path inside the build base; or multiple targets omit `{target}` from `source_dir`. |
| `PI120` | signing | `build.signing.linux` is not supported. |
| `PI121`–`PI127` | signing (Windows) | No Windows target; plaintext `certificate_password`; zero or several identity sources; invalid `store_location`; invalid file or timestamp digest algorithm. |
| `PI128`–`PI130` | signing (macOS) | No macOS target; missing `identity`; `notarization_profile` without `build.macos.package: dmg`. |
| `PI140`–`PI143` | wizard steps | `progress` without a preceding `destination`; `destination` after `progress`; `features` before `destination` or after `progress`. |
| `PI144` | ui | `ui.mode` is not `wizard` or `silent`. |
| `PI145` | ui (warning) | `ui.mode: silent` with an `eula` step: every unattended run will need `--accept-eula`. |
| `PI160` | tasks | Unknown task action. |
| `PI161`–`PI166` | `create_shortcut` | Obsolete `shortcut_path`; missing `target_path`, `name`, or `location`; invalid `location`; `subfolder` is not a simple relative name. |
| `PI167`–`PI172` | `write_registry` | Missing `os.isWindows` predicate; missing or malformed `key_path`; unsupported registry root; `HKLM` in a user-scope install; unsupported `value_kind`. |
| `PI173`–`PI176` | `create_desktop_entry` | Missing `os.isLinux` predicate; missing `file_name`, `name`, or `exec`. |
| `PI177`–`PI179`, `PI203` | `set_permissions` | Missing Linux/macOS/Unix predicate; missing `path` or `mode`; `mode` is not an octal permission such as `755`. |
| `PI180`–`PI188` | services | Missing or invalid `name`; missing `executable`; invalid `scope`; no OS predicate; user scope on Windows; restart policy not valid for launchd or systemd; invalid environment variable name. |
| `PI190`–`PI194` | `file_associations` | Missing or undotted `extension`; missing `description` or `command`; missing `bundle_path` for macOS. |
| `PI195`, `PI196` | `add_to_path` | Invalid `scope`; machine scope in a user-scope install. |
| `PI197`–`PI202` | `file_association` task | No OS predicate; missing or undotted `extension`; missing `description` or `command`; missing `bundle_path` on macOS. |
| `PI204` | tasks | An action other than `file_association` appears in `pre_uninstall` or `post_uninstall`. |
| `PI205`–`PI209` | `set_environment_variable` | Missing or unsupported machine-scope condition, invalid name or value, invalid scope, or machine scope in a user-scope install. |
| `PI210`–`PI212` | `check_prerequisite` | Invalid command or path, missing or invalid message, or invalid failure policy for the phase. |
