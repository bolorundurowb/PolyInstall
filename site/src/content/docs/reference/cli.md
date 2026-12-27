---
title: "CLI command reference"
---

## Command reference

```text
polyinstall --version
polyinstall validate <manifest.yaml> [--base <dir>]
polyinstall build <manifest.yaml> [--base <dir>] [--stubs <dir>] [--verbose] [--json] [--output-manifest <file>]
```

Prefer `validate` while iterating on the manifest. Both commands parse YAML, expand `${ENV}` values, then run schema and semantic checks together and print every collected diagnostic. Any error makes the command exit with code `1`; warnings alone do not. `validate` prints `Manifest is valid.` on success.

| Option | Purpose |
| --- | --- |
| `--base` | Working directory used to resolve file source directories and the output directory. Defaults to the manifest's folder. |
| `--stubs` | Root folder containing per-RID stubs. When omitted, PolyInstall uses a `stubs/` folder next to the CLI (the release layout) if one exists, otherwise `<base>/stubs`. `build.stub_path` in the manifest overrides both. |
| `--verbose`, `-v` | Print extra build detail: per-entry glob counts, resolved RIDs, which stubs folder was chosen, and logo conversion. |
| `--json` | Suppress progress logging and print a JSON summary of the built artifacts to standard output. Useful for scripting and CI. |
| `--output-manifest <file>` | Write the same JSON summary to a file (also suppresses progress logging). Can be combined with `--json`. |
| `--version` | Print the CLI version and exit. |

The JSON summary lists every artifact produced, with `type` set to `installer`, `appimage`, `dmg`, or `portable-zip` and `size` in bytes. It never contains signing credentials.

```json
{
  "product_name": "Contoso Studio",
  "version": "1.4.0",
  "artifacts": [
    {
      "target": "linux-x64",
      "rid": "linux-x64",
      "type": "installer",
      "path": "/work/installer/dist/Contoso Studio-1.4.0-linux-x64",
      "size": 48213504
    },
    {
      "target": "linux-x64",
      "rid": "linux-x64",
      "type": "appimage",
      "path": "/work/installer/dist/Contoso Studio-linux-x64.AppImage",
      "size": 48451072
    }
  ]
}
```
