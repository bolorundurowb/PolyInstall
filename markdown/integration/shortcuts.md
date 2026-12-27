---
title: "Create shortcuts and file associations"
---

## Shortcut and file association behaviour

Shortcut names are display names, not full destination paths. PolyInstall chooses the correct desktop or Start Menu directory from `location` and optional `subfolder`, then combines it with `name`. On Windows, `.lnk` is appended automatically when `name` does not already end with it; `name: "Contoso Studio"` and `name: "Contoso Studio.lnk"` both produce a single `Contoso Studio.lnk` file. Prefer omitting `.lnk` in manifests so the same task reads naturally on Linux and macOS.

```yaml
tasks:
  post_install:
    - require: os.isWindows
      action: create_shortcut
      parameters:
        target_path: "{AppDir}\\ContosoStudio.exe"
        name: "Contoso Studio"        # Do not include .lnk unless you need to be explicit.
        location: start_menu          # start_menu or desktop
        subfolder: "Contoso"
        description: "Launch Contoso Studio"
        icon_path: "{AppDir}\\branding\\contoso.ico"
```

**Do not package generated shortcuts** Do not include `.lnk`, `.desktop`, or symlink shortcut files in your `files` payload just to place launchers on the user's machine. Include the real executable and icon assets, then create launchers with `create_shortcut` or `create_desktop_entry`. This keeps uninstall state accurate and lets PolyInstall place shortcuts in the correct per-user or machine-wide location.

## Where shortcuts land

**Windows:** `start_menu` is the Start Menu Programs folder and `desktop` is the desktop — per-user for `install_scope: user`, all-users for `machine`. **Linux:** `start_menu` is `~/.local/share/applications`. **macOS:** `start_menu` is `~/Applications`. On Linux and macOS, shortcuts are symlinks (or a small launcher script where symlinks are unavailable), and an existing file at that path is restored if creation fails.

## Shortcuts are not tracked for uninstall

Shortcuts, desktop entries, and registry values created by tasks are left in place today. Point shortcuts at files inside `{AppDir}` so a stale shortcut is harmless, and document manual clean-up if it matters to your users.

File associations should normally be declared with top-level `file_associations` entries. Use a leading dot in `extension`, choose a stable `prog_id` that will not change between releases, include the icon file in your payload, and quote `%1` in the open command so paths with spaces work correctly. If `prog_id` is omitted, PolyInstall derives one from the app name and extension, but explicit values are clearer for long-lived products.

```yaml
file_associations:
  - extension: ".cstudio"
    description: "Contoso Studio project"
    prog_id: "ContosoStudio.Project.1"
    icon: "{AppDir}\\branding\\contoso.ico"
    command: '"{AppDir}\\ContosoStudio.exe" "%1"'
    mime_type: "application/x-contoso-studio"     # Linux; optional if the derived type is fine.
    bundle_path: "{AppDir}/Contoso Studio.app"    # macOS; required for macOS associations.
```

Use the `file_association` task action only when an association must be created conditionally in a lifecycle phase. Top-level associations are easier to read, participate in feature selection, and are registered after files are copied.
