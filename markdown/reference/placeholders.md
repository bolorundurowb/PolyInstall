---
title: "Path placeholders and environment variables"
---

## Environment variable substitution

During `build` and `validate`, string values support `${VAR}` and `${VAR:-default}`. This is useful in CI, but avoid embedding secrets because the generated manifest is stored inside the installer binary.

```yaml
metadata:
  version: "${GITHUB_REF_NAME:-0.0.0-local}"

build:
  output_dir: "${DIST_DIR:-dist}"
```

## Path placeholders

| Placeholder | Meaning |
| --- | --- |
| `{AppDir}` | The selected install directory or extracted app directory. |
| `{ProgramFiles}` | The OS-appropriate shared application root: `C:\Program Files` on Windows, `/usr/local` on Linux, and `/Applications` on macOS. |
| `{LocalAppData}` | The current user's local application-data folder (`%LOCALAPPDATA%`, `~/.local/share`, or macOS Application Support). Falls back to the user home directory when unavailable. |
| `{UserHome}` | The current user's home directory. |
| `{Desktop}` | The current user's desktop folder. |
