---
title: "Wizard steps"
---

## wizard\_steps entries

Each wizard step is one screen. The order in the manifest is the order the user sees. Validation enforces a sensible order: a `progress` step needs a `destination` step before it (`PI140`, `PI141`), and a `features` step must sit between `destination` and `progress` (`PI142`, `PI143`). Silent installs still read the `destination` step's `default_path` and honour an `eula` step by requiring `--accept-eula`.

Interactive licence steps require an explicit **I accept** action. The wizard shows the current step, labels forward actions for the task, and hides unavailable actions. The destination step rejects an empty folder path. If installation fails, Close remains available and Back is available when no files have been written. Successful installation opens the finish page. Enter and Escape activate the default and cancel actions.

| Step type | What the user sees | Important fields | When to use it |
| --- | --- | --- | --- |
| `welcome` | An opening screen that introduces the installer. | `title` | Use as the first step for a friendly start. |
| `eula` | A licence or terms screen loaded from a text file. | `title`, `source` | Use when users must read or accept licence text before install. |
| `destination` | A folder picker for the install location. | `title`, `default_path` | Use when the user should choose where the app is installed. For per-user Windows apps, prefer `"{LocalAppData}/YourApp"`. |
| `features` | A full/custom install screen with checkboxes for optional features. | `title` | Use when the manifest defines top-level [`features`](/PolyInstall/reference/features/#features-entries). It is skipped when no features exist. On update, the previous selection is pre-checked. |
| `progress` | A progress screen while tasks run and files are copied. | `title`, `show_logs` (boolean, default `true`) | Use in most installers. Keep `show_logs: true` (or omit it) for the scrolling detail log; set `false` to show only the status line and progress bar. |
| `finish` | A final confirmation screen. | `title` | Use as the last step to show that installation completed. |
