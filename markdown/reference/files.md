---
title: "Payload files"
---

## files entries

`files` tells PolyInstall what to place inside the installer. Each entry starts at one source directory, includes matching files, and then removes anything matched by `exclude`.

| Option | Type | What it does | Example |
| --- | --- | --- | --- |
| `source_dir` | string | Root directory to scan, resolved relative to `--base`. | `app` or `publish/win-x64` |
| `include` | array of strings | Glob patterns to include in the payload. | `"**/*"` includes everything under `source_dir`. |
| `exclude` | array or null | Optional glob patterns removed from the included set. | Use `"**/*.pdb"`, `"**/*.map"`, or `"**/tmp/**"` to skip files you do not want to ship. |
| `features` | array or null | Optional feature ids that gate the matched files. | Omit for core files that are always installed. Set only when users can choose optional components. |

**File path mental model** If you run `polyinstall build manifest.yaml --base ./release-input` and set `source_dir: app`, PolyInstall scans `./release-input/app`. Files are stored in the payload relative to that source directory. `source_dir` must be relative and must not contain `..` (`PI107`, `PI108`), and the build fails if no file matches any entry. The payload path `.polyinstall/` is reserved for PolyInstall's own state.

**Unix permissions** An installer built on Linux or macOS stores each payload file's permission bits and restores them on install, so a script marked executable stays executable. Windows has no Unix mode to record, so an installer built on Windows installs files with the target machine's default mode. Add a `set_permissions` task, with `mode` written as chmod would accept it (`755`, `0644`), when a file must be executable whatever machine built the installer.
