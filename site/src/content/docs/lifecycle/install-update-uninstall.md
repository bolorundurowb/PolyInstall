---
title: "Install, update, repair and uninstall"
---

Every successful run writes state under `<install-dir>/.polyinstall/`. That state is what lets the next installer recognise an existing install, upgrade it in place, and lets the uninstaller remove exactly what was installed.

## Product identity

PolyInstall identifies a product by `metadata.id` when set (a GUID, or any stable string that is hashed into one), otherwise by `metadata.name` plus `metadata.publisher`. Changing these between releases makes the new installer treat the product as unrelated, so it installs side by side instead of updating. Set `metadata.id` before your first public release and never change it.

## What the installer does on each run

| Situation | Mode | Behaviour |
| --- | --- | --- |
| No existing install found | Install | Copy core files and selected features, run tasks, register associations and services, write state. |
| Same product, different `metadata.version` | Update | Install into the existing location, keep the previous feature selection as the starting point, remove files and services that are no longer part of the payload, then register the new version. |
| Same product, same version | Repair | Re-copy files and re-run registration to restore a damaged install. |

Versions are compared for equality only: any different version string is treated as an update, including an older one.

## Install order

1.  Check for processes running from the destination (see below).
2.  Run `tasks.pre_install`.
3.  On update, remove services registered by the previous version that the new manifest no longer declares.
4.  Copy allowed payload files (core plus selected features), matching archive paths by exact spelling. On update, prune files no longer in the payload.
5.  Run `tasks.post_install`.
6.  Register top-level `file_associations` and `services`.
7.  Write `.polyinstall/install-state.json` and `embedded-manifest.json`; on Windows, copy `Uninstall.exe` and register Add/Remove Programs when enabled.

## Running applications

Overwriting a running executable fails on Windows and can corrupt an app on any OS, so before copying files the installer looks for processes whose executable lives under the install directory. The wizard lists them and offers _Close applications and continue_ or _Cancel_; if any cannot be closed, setup stops before touching the disk. Silent installs exit with code `4` unless `--close-apps` is passed. Processes the installer cannot inspect (for example, other users' elevated processes) are skipped.

## Cancelling

## Fresh install

During file copying, both the wizard and silent installer automatically remove files created by the cancelled install and restore any files it overwrote. Once copying finishes, setup completes post-install tasks, registration and metadata.

## Update or repair

The existing install is left in place, not deleted. Run the installer again to finish the update or repair.

## Uninstall

On Windows with `register_arp: true`, users uninstall from Settings › Apps or Control Panel, or you can run `Uninstall.exe` from the install root yourself. The installer itself does not accept `--uninstall`. Interactive uninstall asks whether to remove the named product, with No selected by default. Quiet uninstall (`--quiet`) skips the confirmation.

The uninstaller removes recorded payload and installer files. It preserves other files and removes the install directory only if it is empty. If an older installation has no recorded file inventory, the uninstaller leaves its payload files in place.

```powershell
# Interactive uninstall
& "$env:LOCALAPPDATA\Contoso Studio\Uninstall.exe" --uninstall

# Quiet uninstall (also registered as the ARP QuietUninstallString)
& "$env:LOCALAPPDATA\Contoso Studio\Uninstall.exe" --uninstall --quiet
```

The uninstaller, in order:

1.  Requests elevation if system-scope Windows services were registered.
2.  Runs `tasks.pre_uninstall` then `tasks.post_uninstall` (only `file_association` is allowed there).
3.  Unregisters top-level `file_associations` for the installed features.
4.  Stops and removes registered services.
5.  Removes PATH entries added by `add_to_path`.
6.  Restores environment variables still set to the value installed by `set_environment_variable`.
7.  Removes the Add/Remove Programs entry.
8.  Deletes recorded payload and installer files, then removes the install root if it is empty.

**User data survives uninstall** The uninstaller preserves files outside its inventory. Store settings, caches, and documents at paths separate from files shipped in the payload.

## Safety guards

Uninstall refuses to run when the recorded product id does not match the embedded manifest, and refuses to delete a drive root, the user profile, the Windows or system folders, Program Files, or ProgramData, even if install state points there.

## Linux and macOS

Run the original installer with `--uninstall --install-dir <absolute-directory>`. Use the account that installed user-scope variables. For Linux machine variables or system services, run as root.

## Install state files

| File | Contents |
| --- | --- |
| `.polyinstall/install-state.json` | Product id, name, version, publisher, install location and scope, payload file list, selected features, registered services, PATH additions, association backups, and the Add/Remove Programs key. |
| `.polyinstall/embedded-manifest.json` | The manifest the installer was built with, used for uninstall and future updates. |
| `Uninstall.exe` | Windows only, when `register_arp` is true. |

Treat `.polyinstall/` as owned by PolyInstall: do not ship files under that path in your payload (the build rejects the reserved uninstaller path) and do not edit it by hand.
