---
title: "Run unattended installations"
---

Silent installs run from a terminal, script, configuration-management tool, or software-deployment system with no window and no prompts. Progress is printed as timestamped lines, written to a log file, and the process exits with a [documented exit code](/PolyInstall/experience/silent/#exit-codes).

## Option 1: `ui.mode: silent`

The build uses `PolyInstall.Runtime.Silent`, a console stub with no Avalonia or Skia code. Installers are considerably smaller than wizard installers and are always silent; `--silent` is implied. Choose this for server software, agents, CLIs, and anything deployed by automation.

## Option 2: `--silent` on a wizard installer

Keep the default `ui.mode: wizard` for people who double-click, and let administrators pass `--silent` (or `/S`, `/silent`) for unattended runs. One installer serves both audiences.

```yaml
ui:
  mode: silent            # "wizard" (default) or "silent"
  wizard_steps:
    - type: destination
      default_path: "{LocalAppData}/Contoso Agent"   # used when --install-dir is not given
    - type: progress
```

## Command-line options

Options are case-insensitive. Unrecognised arguments are rejected with exit code `2`, so typos never silently change behaviour.

| Option | What it does | Notes |
| --- | --- | --- |
| `--silent`, `/S`, `/silent` | Run without the wizard. | Required for wizard-mode installers; implied for `ui.mode: silent`. |
| `--install-dir <path>` | Install into this directory. | Must be absolute with no `.` or `..` segments and no control characters. Ignored when the product is already installed: updates and repairs always use the existing location. |
| `--features <list>` | Choose optional features. | Comma-separated feature ids (`samples,sync_agent`), `all`, or `default`. Omitted or `default` uses `default_selected` on a fresh install, or the previously installed selection on update. Unknown ids fail with exit code `2`. |
| `--accept-eula` | Accept the licence non-interactively. | Required whenever `ui.wizard_steps` contains an `eula` step; otherwise the run exits with code `6`. |
| `--close-apps` | Terminate processes running from the install directory, then continue. | Without it, a running copy of the app stops the install with exit code `4`. |
| `--log <path>` | Write the timestamped log to this file. | Must be absolute, must not already exist, and must not resolve through a symlink; its folder must exist. When omitted, the log goes to `install.log` in a new private `polyinstall-log-<random>` folder under the system temp directory, and the path is printed at start-up. |
| `--help`, `-h`, `/?` | Print usage and exit codes, then exit `0`. | Nothing is extracted or installed. |

## How the install directory is chosen

1.  An existing install of the same product (found through install state or, on Windows, Add/Remove Programs) — updates and repairs never move.
2.  `--install-dir`.
3.  The `default_path` of the manifest's `destination` step, with placeholders expanded.
4.  The built-in default: `{LocalAppData}/<name>` for Windows user scope, otherwise `{ProgramFiles}/<name>` (`C:\Program Files`, `/usr/local`, or `/Applications`).

If the chosen directory already holds install state for a _different_ product, the run stops with exit code `7` rather than overwrite it.

## Exit codes

| Code | Meaning | Typical fix |
| --- | --- | --- |
| `0` | Install, update, or repair completed (or `--help` was shown). | — |
| `1` | Unexpected error. | Read the last lines of the log for the error message. |
| `2` | Invalid arguments: unknown flag, bad path, unknown feature id, unusable log path, or no install directory could be resolved. | Correct the command line; run with `--help`. |
| `3` | Elevation was needed but was denied, unsupported, or failed. | Accept the UAC prompt on Windows, or re-run under `sudo` on Linux/macOS for system-scope services. |
| `4` | Processes are still running from the install directory. | Close the app, or pass `--close-apps`. |
| `5` | Cancelled by Ctrl+C or `SIGTERM`. | Re-run when ready. A cancelled fresh install is cleaned up automatically. |
| `6` | The manifest has an `eula` step and `--accept-eula` was not given. | Review the licence and pass `--accept-eula`. |
| `7` | Another product is already installed at the destination. | Choose a different `--install-dir`. |

## Elevation

On Windows, a silent install that needs administrator rights — `install_scope: machine`, a Windows service, or updating an existing machine-wide install — relaunches itself through UAC, waits for the elevated copy to finish, and returns its exit code. The elevated copy appends to the same log file, so one log covers the whole run. On Linux and macOS, PolyInstall never escalates by itself: if a system-scope service is involved and the installer is not running as root, it exits with code `3` and asks you to re-run under `sudo`.

## Examples

```bash
# Linux / macOS: per-user install with all features and a known log path
./ContosoAgent-linux-x64 --install-dir "$HOME/.local/share/ContosoAgent" \
  --features all --log "$HOME/contoso-install.log"
echo "exit code: $?"

# System-scope service on Linux: run as root
sudo ./ContosoAgent-linux-x64 --install-dir /opt/contoso-agent --accept-eula
```

```powershell
# Windows, silent stub (ui.mode: silent) — a console app, so exit codes flow directly
.\ContosoAgent-windows-x64.exe --install-dir "C:\Tools\ContosoAgent" --close-apps
$LASTEXITCODE

# Windows, wizard stub with --silent — a GUI-subsystem app, so wait for it explicitly
$p = Start-Process .\ContosoStudio-windows-x64.exe `
  -ArgumentList '--silent', '--features', 'default', '--accept-eula' -Wait -PassThru
$p.ExitCode
```

**Silent mode and licences** If your manifest includes an `eula` step and sets `ui.mode: silent`, validation warns (`PI145`) because every unattended run will need `--accept-eula`. That is often the right choice for commercial licences; remove the step if unattended deployment should not require it.
