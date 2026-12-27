---
title: "Task entries"
---

## InstallTask entries

| Option | Type | What it does | Beginner guidance |
| --- | --- | --- | --- |
| `require` | string or null | Optional OS predicate. Supported values include `os.isWindows`, `os.isLinux`, `os.isOSX`, `os.isMacOS`, and `os.isUnix`. | Use it for platform-specific tasks. Omit it when a task should run on every OS. |
| `action` | string | Task action to run. Supported actions are `create_shortcut`, `write_registry`, `create_desktop_entry`, `set_permissions`, `add_to_path`, `set_environment_variable`, `check_prerequisite` and `file_association`. Unknown actions fail with `PI160`. | Choose the action first, then fill `parameters` with the keys that action expects. In uninstall phases, only `file_association` is valid. |
| `parameters` | object or null | Action-specific key/value map. String values can use path placeholders such as `{AppDir}`, `{ProgramFiles}`, `{LocalAppData}`, `{UserHome}`, and `{Desktop}`. | Parameter names are snake\_case. The required keys depend on the selected `action`. |
| `features` | array or null | Optional feature ids that gate this task. | Omit for tasks that always run. Set only when the task belongs to an optional feature. |
