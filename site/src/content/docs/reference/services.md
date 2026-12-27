---
title: "Services"
---

## services entries

`services` registers background processes with the platform service manager: the Windows Service Control Manager, systemd on Linux, and launchd on macOS. Services are registered after files are copied, refreshed on update, and stopped and removed on uninstall. Every entry needs a `require` OS predicate (`PI184`), so write one entry per platform.

| Option | Type | What it does | Guidance |
| --- | --- | --- | --- |
| `require` | string | OS predicate choosing the service manager. | `os.isWindows`, `os.isLinux`, or `os.isMacOS`/`os.isOSX`. |
| `name` | string | Service name; on macOS, the launchd label. | Letters, digits, `.`, `_`, and `-` only (`PI181`). Reverse-DNS names such as `com.contoso.agent` work everywhere. |
| `display_name` | string or null | Friendly name where the platform distinguishes it (Windows). | Optional. |
| `description` | string or null | Service description. | Optional. |
| `scope` | string | `system` (default) or `user`. | Windows supports `system` only (`PI185`) and requests elevation for it. On Linux/macOS, `system` requires running the installer as root. |
| `executable` | string | Path to the program to run. Supports placeholders. | Usually under `{AppDir}`. Required (`PI182`). |
| `arguments` | array of strings or null | Command-line arguments; each item is one argument. Supports placeholders. | For example `["--service", "--port", "8080"]`. |
| `working_directory` | string or null | Working directory for the process. Supports placeholders. | Often `{AppDir}`. |
| `enabled` | boolean | Start automatically at boot or login. Defaults to `true`. | Set `false` for services users start on demand. |
| `start` | boolean | Start the service immediately after install. Defaults to `false`. | Set `true` when the app expects the service to be running. |
| `restart` | string or null | Restart policy. | systemd: `no`, `always`, `on-success`, `on-failure`, `on-abnormal`, `on-watchdog`, `on-abort` (`PI187`). launchd: `always` or `on-failure` (`PI186`). |
| `environment` | map or null | Environment variables for systemd and launchd. Values support placeholders. | Shell-style names such as `APP_HOME` (`PI188`). Do not put secrets here; the manifest is embedded in the installer. |
| `features` | array or null | Feature ids that gate the service. | Omit for services that are always installed. |

```yaml
services:
  - name: ContosoAgent
    require: os.isWindows
    scope: system                      # Windows: system only; triggers a UAC prompt
    display_name: "Contoso Agent"
    executable: "{AppDir}\\contoso-agent.exe"
    arguments: ["--service"]
    start: true
  - name: com.contoso.agent
    require: os.isLinux
    scope: user                        # systemd --user unit; no root needed
    executable: "{AppDir}/contoso-agent"
    working_directory: "{AppDir}"
    restart: on-failure
    environment:
      CONTOSO_HOME: "{AppDir}"
  - name: com.contoso.agent
    require: os.isMacOS
    scope: user                        # ~/Library/LaunchAgents; system uses /Library/LaunchDaemons
    executable: "{AppDir}/contoso-agent"
    restart: always
```
