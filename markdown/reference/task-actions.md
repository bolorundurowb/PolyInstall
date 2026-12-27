---
title: "Task action parameters"
---

## Task action parameters

| Action | Platforms | Typical parameters | What it is for |
| --- | --- | --- | --- |
| `create_shortcut` | Windows, Linux, macOS | `target_path`, `name`, `location` (`desktop` or `start_menu`), optional `subfolder`, `description`, optional `icon_path`. | Create a user-facing launcher, such as a desktop shortcut. |
| `write_registry` | Windows only (needs `require: os.isWindows`) | `key_path` (`HKCU\…` or `HKLM\…`, long forms accepted), optional `value_name`, `value`, and `value_kind` (`string`/`reg_sz`, `expand_string`/`reg_expand_sz`, or `dword`/`reg_dword`). | Write app metadata or settings to the Windows Registry. `HKLM` requires `install_scope: machine` (`PI171`). |
| `create_desktop_entry` | Linux only (needs `require: os.isLinux`) | `file_name`, `name`, `exec`, optional `icon`, optional `comment`. | Create a Freedesktop `.desktop` launcher so the app appears in desktop menus. |
| `set_permissions` | Linux, macOS (needs `os.isLinux`, `os.isMacOS`, or `os.isUnix`) | `path` and `mode`, written as octal digits such as `755` or `0644`. A digit `8` or `9` fails validation with `PI203`. | Make a copied file executable or adjust Unix permissions after install. |
| `add_to_path` | Windows, Linux, macOS | Optional `path` (defaults to install directory), optional `scope` (`user` or `machine`). | Add an installed CLI or tool directory to PATH. Machine scope requires `build.windows.install_scope: machine`. Entries are recorded and removed on uninstall. |
| `check_prerequisite` | Windows, Linux, macOS | Exactly one of `command` or `path`, a single-line `message`, and optional `on_failure`. | Check for a prerequisite in `pre_install` or `post_install`. The default `warn` writes the message to the log and wizard finish page. Use `abort` in `pre_install` to stop before copying payload files. |
| `set_environment_variable` | Windows and Linux (user and machine), macOS (user) | `name`, `value` (supports path placeholders) and optional `scope` (`user` by default or `machine`). | Set a persistent environment variable during install. Machine scope requires `build.windows.install_scope: machine` and `require: os.isWindows` or `require: os.isLinux`. Use `add_to_path` for PATH. On Linux and macOS, use a shell identifier and a single-line value. Open a new shell that reads the updated profile. Linux machine scope writes a root-managed fragment in `/etc/profile.d`. |
| `file_association` | Windows, Linux, macOS (needs an OS `require` predicate) | `extension`, `description`, `command`, optional `prog_id`, `icon`, `mime_type`, and macOS `bundle_path`. | Register or unregister an association during a lifecycle phase. Prefer top-level `file_associations` for normal app associations. |

A prerequisite `command` is a bare executable name such as `clang` or `link.exe`. Setup searches absolute PATH entries and never launches the command. Windows uses `PATHEXT`. Linux and macOS check executable permission bits. A prerequisite `path` checks that a file exists, accepts absolute paths and installer placeholders, and rejects `..` segments. Use `require` or `features` to limit checks to the relevant platform or component.

```text
tasks:
  pre_install:
    - action: check_prerequisite
      parameters:
        command: clang
        message: "Install Clang before using the compiler tools."
        on_failure: warn
```

Uninstall restores the previous managed environment variable value or removes the setting if setup created it. If the variable changed since setup last wrote it, uninstall leaves it alone. Use a unique name per product and the same account for setup, repair and uninstall when the product manages user-scope variables. PolyInstall saves the previous value in install state, so use this action for non-secret settings.

**Placeholders you will use often** `{AppDir}` means the chosen install directory, `{ProgramFiles}` means the OS program files location, `{LocalAppData}` means the current user's local application-data folder, `{UserHome}` means the current user's home folder, and `{Desktop}` means the current user's desktop folder.
